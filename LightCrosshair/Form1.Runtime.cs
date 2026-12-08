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
    private bool _reapplyColors;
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
            _tray.ShowBalloonTip(4000, "LightCrosshair", TextFor("SuggestGame", name), ToolTipIcon.Info);
            RuntimeUpdated?.Invoke();
        }
    }
    internal void RefreshContext()
    {
        if (!_ready || _closing) return;
        _context = GameRules.Evaluate(Document, _contextProcess);
        Runtime.ActiveGameProfileId = _context.Game?.Id;
        Runtime.ActiveCrosshairId = _context.CrosshairId;
        if (Runtime.Monitors.Count == 0)
            Runtime.Monitors = MonitorNames.Populate(Screen.AllScreens.Select(s => new MonitorInfo { DeviceName = s.DeviceName, IsPrimary = s.Primary, Width = s.Bounds.Width, Height = s.Bounds.Height }));
        var colors = _colorPreview ?? _context.DisplayColors;
        string colorsKey = (_context.Game?.Id ?? "") + ":" + System.Text.Json.JsonSerializer.Serialize(colors, ContractJson.Options);
        if (_colorsKey != colorsKey) { _colorsKey = colorsKey; Runtime.DisplayColorsError = null; _ = _colors.SetAsync(colors); }
        else if (_reapplyColors && colors is not null) _ = _colors.SetAsync(colors);
        _reapplyColors = false;
        _fps.Configure(_context.FpsEnabled, _foregroundPid, Document.Settings.FpsOverlay, Document.Settings.MonitorDeviceName, Document.Settings.Language);
        ConfigureInput(); ConfigureRecording(); UpdateTrayText();
        RefreshOverlay(); RuntimeUpdated?.Invoke();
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
        _pipe?.Publish(IpcEvents.CloseRequested, null);
        await _fps.StopAsync();
        Task restoreColors = _colors.SetAsync(null);
        // Never turn a failed migration/load into a successful default-store marker.
        await _mutations.WaitAsync();
        try { if (_ready) await Store.SaveAsync(Document); }
        catch (Exception ex) { Program.LogError(ex, "Shutdown store"); }
        finally { _mutations.Release(); }
        await restoreColors;
        if (CleanupRequested) await _gpuProbe;
        _allowClose = true; Close();
    }
}
