using System.Diagnostics;
using System.Drawing.Imaging;
using System.Text.Json;
using LightCrosshair.Contracts;
using LightCrosshair.Core;

namespace LightCrosshair;

internal sealed partial class Form1
{
    private PipeServer? _pipe;
    private CommandPipe? _commands;
    private readonly RenderWorker _renders = new();
    private readonly SemaphoreSlim _mutations = new(1, 1);
    private CancellationTokenSource? _previewTimeout;
    private bool _runtimePending;
    private long _lastRuntimeEvent;
    private void InitializePipe()
    {
        _pipe = new(Program.PipeName,
            request => OnUiAsync(() => HandleRequestAsync(request)),
            () => OnUiAsync(() => { _renders.DropPending(); _colorPreview = null; _compareOriginal = false; RefreshContext(); EndPreview(); SetInputCapture(false); return Task.FromResult<object?>(null); }));
        _commands = new(Program.CommandPipeName,
            async (verb, name) => await OnUiAsync(async () => await RunCommandAsync(verb, name)) as string ?? CommandPipe.Failed);
        RuntimeUpdated += QueueRuntimeEvent;
    }
    private Task<object?> OnUiAsync(Func<Task<object?>> action)
    {
        var completion = new TaskCompletionSource<object?>(TaskCreationOptions.RunContinuationsAsynchronously);
        if (IsDisposed || !IsHandleCreated) return Task.FromResult<object?>(null);
        try
        {
            BeginInvoke(new Action(async () =>
            {
                try { completion.SetResult(await action()); }
                catch (Exception ex) { completion.SetException(ex); }
            }));
        }
        catch (InvalidOperationException) { completion.TrySetResult(null); }
        return completion.Task;
    }
    private Snapshot Snapshot() => new() { Store = Document, Runtime = Runtime };
    private void QueueRuntimeEvent()
    {
        if (_runtimePending || _pipe?.IsConnected != true || _closing) return;
        _runtimePending = true; _ = FlushRuntimeEventAsync();
    }
    private async Task FlushRuntimeEventAsync()
    {
        await Task.Delay((int)Math.Max(1, 100 - (Environment.TickCount64 - _lastRuntimeEvent)));
        _runtimePending = false;
        if (_closing || IsDisposed) return;
        _lastRuntimeEvent = Environment.TickCount64; _pipe?.Publish(IpcEvents.RuntimeChanged, Runtime);
    }
    private static T Payload<T>(IpcEnvelope request)
    {
        if (request.Payload is not { ValueKind: JsonValueKind.Object } element) throw new CoreException(IpcErrorCodes.BadRequest, "Payload required.");
        return element.Deserialize<T>(ContractJson.Options) ?? throw new CoreException(IpcErrorCodes.BadRequest, "Payload required.");
    }
    private async Task<object?> MutateAsync(Func<StoreDocument, Task<object?>> change, bool resetInput = false, Func<Task>? rollback = null)
    {
        await _mutations.WaitAsync();
        try
        {
            var next = Validation.Copy(Document);
            object? result = await change(next);
            try { await Store.SaveAsync(next); }
            catch
            {
                if (rollback is not null)
                    try { await rollback(); }
                    catch (Exception ex) { Program.LogError(ex, "Rollback driver cap"); }
                throw;
            }
            Document = next;
            if (resetInput) _bindingsKey = null;
            RefreshContext();
            _pipe?.Publish(IpcEvents.SnapshotChanged, Snapshot());
            return result;
        }
        finally { _mutations.Release(); }
    }
    internal async Task<object?> ToggleVisibilityAsync()
    {
        // After a hide key, "show" only has to bring the crosshair back.
        if (_switching.Restore() && RequestedVisibility)
        { RefreshOverlay(); QueueRuntimeEvent(); return null; }
        return await SetVisibilityAsync(!RequestedVisibility);
    }
    private bool RequestedVisibility => _manualVisibility ?? Document.Settings.CrosshairVisible;
    private async Task<object?> SetVisibilityAsync(bool desired)
    {
        _manualVisibility = desired; RefreshOverlay(); QueueRuntimeEvent();
        try
        {
            return await MutateAsync(next => { next.Settings.CrosshairVisible = desired; return Task.FromResult<object?>(null); });
        }
        finally
        {
            if (_manualVisibility == desired) _manualVisibility = null;
            RefreshOverlay(); QueueRuntimeEvent();
        }
    }
    /// <summary>One command from the command line; the answer is a <see cref="CommandPipe"/> reply word.</summary>
    internal async Task<string> RunCommandAsync(string verb, string? name)
    {
        if (_closing || !_ready) return CommandPipe.Failed;
        switch (verb)
        {
            case "toggle": await ToggleVisibilityAsync(); break;
            case "show": case "hide":
                bool show = verb == "show", restored = show && _switching.Restore();
                if (RequestedVisibility != show) await SetVisibilityAsync(show);
                else if (restored) { RefreshOverlay(); QueueRuntimeEvent(); }
                break;
            case "next": case "previous": await CycleCrosshairAsync(verb == "next"); break;
            case "crosshair":
                var design = Document.Crosshairs.FirstOrDefault(d => string.Equals(d.Name, name, StringComparison.OrdinalIgnoreCase));
                if (design is null) return CommandPipe.NotFound;
                await SelectCrosshairAsync(design.Id);
                break;
            default: return CommandPipe.Failed;
        }
        return CommandPipe.Ok;
    }
    private async Task<object?> HandleRequestAsync(IpcEnvelope request)
    {
        if (_closing) throw new CoreException(IpcErrorCodes.Internal, "Core is stopping.");
        switch (request.Method)
        {
            case IpcMethods.SetInputCapture: SetInputCapture(Payload<InputCaptureRequest>(request).Active); return null;
            case IpcMethods.GetSnapshot:
                // Packaged: the user can turn the startup task off in Task Manager; show the real state.
                bool? startup = await StartupRegistration.PackagedStateAsync();
                if (StartupRegistration.NeedsSync(Document.Settings.StartWithWindows, startup))
                    await MutateAsync(next => { next.Settings.StartWithWindows = startup!.Value; return Task.FromResult<object?>(null); });
                return Snapshot();
            case IpcMethods.SaveCrosshair:
                var design = Validation.Design(Payload<CrosshairDesign>(request), Store.ImagesDirectory);
                design.UpdatedAt = DateTimeOffset.UtcNow;
                return await MutateAsync(next =>
                {
                    int index = next.Crosshairs.FindIndex(d => d.Id == design.Id);
                    if (index < 0) next.Crosshairs.Add(design); else next.Crosshairs[index] = design;
                    return Task.FromResult<object?>(design);
                });
            case IpcMethods.DeleteCrosshair:
                string id = Payload<IdRequest>(request).Id;
                return await MutateAsync(next =>
                {
                    if (id == next.Settings.DefaultCrosshairId || next.GameProfiles.Any(g => g.CrosshairId == id) ||
                        next.Settings.AlternateRules.Any(r => r.CrosshairId == id)) throw Validation.Invalid("Crosshair is in use.");
                    if (next.Crosshairs.RemoveAll(d => d.Id == id) == 0) throw new CoreException(IpcErrorCodes.NotFound, "Crosshair not found.");
                    // Its own shortcut means nothing without it.
                    next.Settings.CrosshairKeys.RemoveAll(k => k.CrosshairId == id);
                    return Task.FromResult<object?>(null);
                });
            case IpcMethods.SaveGameProfile:
                GameProfile? appliedOld = null, appliedNext = null;
                return await MutateAsync(async next =>
                {
                    var game = Validation.Game(Payload<GameProfile>(request), next);
                    var old = next.GameProfiles.FirstOrDefault(g => g.Id == game.Id);
                    await ApplyDriverCapAsync(old, game);
                    appliedOld = old; appliedNext = game;
                    next.GameProfiles.RemoveAll(g => g.Id == game.Id); next.GameProfiles.Add(game);
                    return game;
                }, resetInput: true, rollback: () => ApplyDriverCapAsync(appliedNext, appliedOld));
            case IpcMethods.DeleteGameProfile:
                GameProfile? deletedGame = null;
                return await MutateAsync(async next =>
                {
                    string gameId = Payload<IdRequest>(request).Id;
                    var old = next.GameProfiles.FirstOrDefault(g => g.Id == gameId) ?? throw new CoreException(IpcErrorCodes.NotFound, "Game profile not found.");
                    await ApplyDriverCapAsync(old, null); deletedGame = old; next.GameProfiles.Remove(old);
                    next.Settings.AlternateRules.RemoveAll(r => r.GameProfileId == gameId); return null;
                }, resetInput: true, rollback: () => ApplyDriverCapAsync(null, deletedGame));
            case IpcMethods.SaveSettings:
                var previousSettings = Validation.Copy(Document.Settings);
                bool startupTouched = false;
                object? savedSettings;
                try
                {
                    savedSettings = await MutateAsync(async next =>
                    {
                        next.Settings = Validation.Settings(Payload<AppSettings>(request), next.Crosshairs);
                        if (next.Settings.StartWithWindows != previousSettings.StartWithWindows)
                        { startupTouched = true; next.Settings.StartWithWindows = await StartupRegistration.ApplyAsync(next.Settings.StartWithWindows); }
                        return next.Settings;
                    }, resetInput: true);
                }
                catch
                {
                    try { if (startupTouched) await StartupRegistration.ApplyAsync(previousSettings.StartWithWindows); }
                    catch (Exception ex) { Program.LogError(ex, "Restore autostart registration"); }
                    throw;
                }
                return savedSettings;
            case IpcMethods.PreviewDisplayColors:
                var colorsPreview = Payload<DisplayColorsPreviewRequest>(request);
                _colorPreview = Validation.Colors(colorsPreview.Colors); _compareOriginal = colorsPreview.Original;
                await ApplyColorsAsync(force: true);
                return null;
            case IpcMethods.Preview:
                var preview = Payload<PreviewRequest>(request).Design;
                if (preview is null) { EndPreview(); return null; }
                PreviewDesign = Validation.Design(preview, Store.ImagesDirectory);
                _previewTimeout?.Cancel(); _previewTimeout?.Dispose(); _previewTimeout = new();
                _ = ExpirePreviewAsync(_previewTimeout.Token); RefreshOverlay(); QueueRuntimeEvent(); return null;
            case IpcMethods.Render:
                var render = Payload<RenderRequest>(request);
                render.Design = Validation.Design(render.Design, Store.ImagesDirectory);
                render.CanvasSize = Math.Clamp(render.CanvasSize, 16, 512);
                if (render.Background is not null) render.Background = Validation.Color(render.Background);
                // One lazy below-normal worker owns IPC raster/PNG work. Pending
                // thumbnails are discarded when their connection or window is gone.
                var connection = _pipe;
                return await _renders.Enqueue(() =>
                {
                    using var bitmap = Renderer.Render(render.Design, render.CanvasSize, render.Background);
                    using var png = new MemoryStream(); bitmap.Save(png, ImageFormat.Png);
                    return new RenderResponse { PngBase64 = Convert.ToBase64String(png.ToArray()) };
                }, connection?.ConnectionToken ?? CancellationToken.None, () => connection?.IsConnected == true && !UiLaunch.IsParked(connection.ClientProcessId));
            case IpcMethods.ListProcesses:
                return await Task.Run(() =>
                {
                    var processes = new List<ProcessEntry>();
                    foreach (var process in Process.GetProcesses())
                        using (process)
                            try
                            {
                                if (process.MainWindowHandle != IntPtr.Zero)
                                    processes.Add(new() { ProcessName = process.ProcessName.ToLowerInvariant() + ".exe", WindowTitle = process.MainWindowTitle, ExePath = process.MainModule?.FileName });
                            }
                            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException) { }
                    return processes.OrderBy(p => p.ProcessName).ToList();
                });
            case IpcMethods.AcceptSuggestion:
                return await MutateAsync(next =>
                {
                    string process = Validation.ProcessName(Payload<TextPayload>(request).Value);
                    if (!KnownGames.Entries.TryGetValue(process, out string? name)) throw Validation.Invalid("Unknown suggestion.");
                    var game = Validation.Game(new() { ProcessName = process, Name = name, CrosshairId = next.Settings.DefaultCrosshairId }, next);
                    next.GameProfiles.Add(game); Runtime.PendingSuggestion = null; return Task.FromResult<object?>(game);
                });
            case IpcMethods.DismissSuggestion:
                return await MutateAsync(next =>
                {
                    string process = Validation.ProcessName(Payload<TextPayload>(request).Value);
                    if (!next.Settings.DismissedSuggestions.Contains(process)) next.Settings.DismissedSuggestions.Add(process);
                    Runtime.PendingSuggestion = null; return Task.FromResult<object?>(null);
                });
            case IpcMethods.Quit: BeginInvoke(new Action(Close)); return null;
            // Both return at once; progress and result arrive in RuntimeState.Update.
            case IpcMethods.CheckForUpdates: _ = _updates?.CheckAsync(manual: true); return null;
            case IpcMethods.InstallUpdate: _ = _updates?.InstallAsync(); return null;
            default: return await HandleLibraryRequestAsync(request);
        }
    }
    private async Task ExpirePreviewAsync(CancellationToken token)
    {
        try { await Task.Delay(TimeSpan.FromMinutes(10), token); if (!IsDisposed) EndPreview(); }
        catch (OperationCanceledException) { }
    }
    private void EndPreview()
    {
        _previewTimeout?.Cancel(); _previewTimeout?.Dispose(); _previewTimeout = null;
        PreviewDesign = null; if (!_closing && !IsDisposed) { RefreshOverlay(); QueueRuntimeEvent(); }
    }
}
