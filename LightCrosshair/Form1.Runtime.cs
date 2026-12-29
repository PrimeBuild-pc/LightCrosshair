using LightCrosshair.Contracts;
using LightCrosshair.Core;
using LightCrosshair.GpuDriver;

namespace LightCrosshair;

internal sealed partial class Form1
{
    private readonly ColorSession _colors = new(Program.DataRoot);
    private readonly FpsOverlay _fps = new();
    private DisplayManager? _foreground;
    private GameContext? _context;
    private string? _contextProcess, _colorsKey;
    private int _foregroundPid;
    private DisplayColorSettings? _colorPreview;
    private bool? _holdOverride;
    private bool _reapplyColors, _compareOriginal;
    private DesktopZoom? _zoom;
    private readonly HashSet<string> _suggested = new();
    private bool _closing, _allowClose;
    internal event Action? RuntimeUpdated;
    private Task _gpuProbe = Task.CompletedTask;
    private void InitializeRuntime()
    {
        var vendor = GpuDetectionService.DetectVendor(out _);
        Runtime.Gpu = GpuCapabilityProbe.Initial(vendor);
        if (vendor == GpuVendorKind.Nvidia) _gpuProbe = ProbeNvidiaAsync(vendor);
        _foreground = new(OnForeground);
        _foreground.Refresh(); RefreshContext();
    }
    // The probes run in the isolated helper process, off the UI thread, so startup does not wait for NVAPI.
    private async Task ProbeNvidiaAsync(GpuVendorKind vendor)
    {
        NvidiaHelperResponse? response = null;
        try { response = await Task.Run(() => new NvidiaHelperProcessClient().Run(NvidiaHelperRequest.ProbeCapabilities())); }
        catch (Exception ex) { Program.LogError(ex, "NVIDIA capability probe"); }
        var gpu = GpuCapabilityProbe.FromProbe(vendor, response);
        Program.LogLifecycle($"NVIDIA capabilities: vibrance={gpu.NvidiaDigitalVibrance} ({gpu.NvidiaDigitalVibranceReason}); fps-cap={gpu.NvidiaFpsCap} ({gpu.NvidiaFpsCapReason})", nameof(Form1));
        if (IsDisposed || _closing) return;
        Runtime.Gpu = gpu; RuntimeUpdated?.Invoke();
    }
    private void OnForeground(string? process, int pid)
    {
        if (IsDisposed || _closing) return;
        ReleaseHolds();
        _ = FollowUpFocusAsync();
        _ = ShowExclusiveNoticeAsync(process ?? "");
        Runtime.ForegroundProcess = process;
        if (process == "lightcrosshair.ui.exe") { RefreshOverlay(); RuntimeUpdated?.Invoke(); return; }
        if (process != _contextProcess) _holdOverride = null;
        _contextProcess = process; _foregroundPid = pid;
        // Re-apply on every focus change: some games reset the ramp when they regain focus. A live session makes this flicker-free.
        _reapplyColors = true;
        RefreshContext();
        if (process is not null && Document.Settings.SuggestKnownGames && KnownGames.Entries.TryGetValue(process, out string? name) &&
            !Document.GameProfiles.Any(g => g.ProcessName == process) && !Document.Settings.DismissedSuggestions.Contains(process) && _suggested.Add(process))
        {
            Runtime.PendingSuggestion = new() { ProcessName = process, DisplayName = name };
            Balloon(4000, TextFor("SuggestGame", name), ToolTipIcon.Info);
            RuntimeUpdated?.Invoke();
        }
    }
    internal void RefreshContext()
    {
        if (!_ready || _closing) return;
        _context = GameRules.Evaluate(Document, _contextProcess);
        if (Runtime.ActiveGameProfileId != _context.Game?.Id) _switching.Clear();
        Runtime.ActiveGameProfileId = _context.Game?.Id;
        Runtime.ActiveCrosshairId = _context.CrosshairId;
        // Another game or crosshair took over: keep what was adjusted and leave the mode.
        if (_adjusting && (_adjust!.GameId != _context.Game?.Id || _adjust.CrosshairId != _context.CrosshairId)) _ = FinishAdjustAsync();
        if (_context.Game?.CenterOnWindow == true) (_gameWindow ??= new(RefreshOverlay)).Watch(_foregroundPid);
        else _gameWindow?.Watch(0);
        if (Runtime.Monitors.Count == 0)
            Runtime.Monitors = MonitorNames.Populate(Screen.AllScreens.Select(s => new MonitorInfo { DeviceName = s.DeviceName, IsPrimary = s.Primary, Width = s.Bounds.Width, Height = s.Bounds.Height }));
        _fps.Configure(_context.FpsEnabled, _foregroundPid, Document.Settings.FpsOverlay, Document.Settings.MonitorDeviceName, Document.Settings.Language);
        ConfigureInput(); ConfigureRecording(); UpdateTrayText();
        RefreshOverlay(); RuntimeUpdated?.Invoke();
    }
    // Called by RefreshOverlay, where every change of context, binding state, settings and monitors already ends.
    private void ApplyDisplayEffects()
    {
        if (_context is null || _closing) return;
        _ = ApplyColorsAsync(_reapplyColors);
        _reapplyColors = false;
        var settings = Document.Settings;
        var zoom = EffectActive(9006) ? DesktopZoom.Around(OverlayMonitorSelector.ResolveBounds(settings.MonitorDeviceName), settings.Zoom.Level, settings.Zoom.Smooth) : null;
        if (_zoom == zoom) return;
        _zoom = zoom;
        _ = ApplyZoomAsync(zoom);
    }
    private Task ApplyColorsAsync(bool force)
    {
        if (_closing) return Task.CompletedTask; // A late preview must not undo the restore on exit.
        var colors = _compareOriginal ? null : _colorPreview ?? _context?.DisplayColors;
        var tint = DarkBoostTint.Neutral;
        if (EffectActive(9007) && !_compareOriginal) (colors, tint) = DarkBoost.Apply(colors, Document.Settings.DarkBoost);
        string key = (_context?.Game?.Id ?? "") + ":" + tint + System.Text.Json.JsonSerializer.Serialize(colors, ContractJson.Options);
        if (_colorsKey != key) { _colorsKey = key; Runtime.DisplayColorsError = null; }
        else if (!force || colors is null) return Task.CompletedTask;
        return _colors.SetAsync(colors, tint);
    }
    private async Task ApplyZoomAsync(DesktopZoom? zoom)
    {
        string? error = await _colors.ZoomAsync(zoom);
        if (error is not null) Program.WriteLog("Zoom: " + error);
        if (IsDisposed || _closing || _zoom != zoom || (zoom is null && error is null) || Runtime.ZoomFailed == error is not null) return;
        Runtime.ZoomFailed = error is not null; QueueRuntimeEvent();
        if (error is not null) Balloon(5000, TextFor("ZoomFailed"), ToolTipIcon.Warning);
    }
    internal async Task ApplyDriverCapAsync(GameProfile? old, GameProfile? next)
    {
        if (old?.NvidiaFpsCap == next?.NvidiaFpsCap && old?.ProcessName == next?.ProcessName) return;
        if (old?.NvidiaFpsCap is null && next?.NvidiaFpsCap is null) return;
        await _gpuProbe;
        if (!Runtime.Gpu.NvidiaFpsCap) throw new CoreException(IpcErrorCodes.Unsupported, "NVIDIA FPS cap unavailable.");
        await Task.Run(() =>
        {
            var helper = new NvidiaHelperProcessClient();
            if (old?.NvidiaFpsCap is not null && (next?.NvidiaFpsCap is null || old.ProcessName != next.ProcessName) && !helper.Run(NvidiaHelperRequest.ClearFpsCap(old.ProcessName)).Success)
                throw new CoreException(IpcErrorCodes.Internal, "Unable to clear the previous driver cap.");
            if (next?.NvidiaFpsCap is not null && !helper.Run(NvidiaHelperRequest.SetFpsCap(next.ProcessName, next.NvidiaFpsCap.Value)).Success)
            {
                if (old?.NvidiaFpsCap is not null) helper.Run(NvidiaHelperRequest.SetFpsCap(old.ProcessName, old.NvidiaFpsCap.Value));
                throw new CoreException(IpcErrorCodes.Internal, "Unable to apply the driver cap.");
            }
        });
    }
    protected override async void OnFormClosing(FormClosingEventArgs e)
    {
        if (_allowClose) { base.OnFormClosing(e); return; }
        e.Cancel = true; base.OnFormClosing(e);
        if (_closing) return;
        _closing = true; _foreground?.Dispose(); _foreground = null;
        _gameWindow?.Dispose(); _gameWindow = null;
        _pipe?.Publish(IpcEvents.CloseRequested, null);
        Task restoreColors = Task.WhenAll(_colors.ZoomAsync(null), _colors.SetAsync(null));
        await _fps.StopAsync();
        // Never turn a failed migration/load into a successful default-store marker.
        await _mutations.WaitAsync();
        try
        {
            if (_adjusting && _adjust!.Changed) _adjust.Commit(Document);
            if (_ready) await Store.SaveAsync(Document);
        }
        catch (Exception ex) { Program.LogError(ex, "Shutdown store"); }
        finally { _mutations.Release(); }
        await restoreColors;
        if (CleanupRequested) await _gpuProbe;
        _allowClose = true; Close();
    }
}
