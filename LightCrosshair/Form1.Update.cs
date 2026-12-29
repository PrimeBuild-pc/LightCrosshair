using System.Diagnostics;
using LightCrosshair.Contracts;
using LightCrosshair.Core;

namespace LightCrosshair;

internal sealed partial class Form1
{
    private UpdateService? _updates;
    private ToolStripMenuItem _updateItem = null!;
    private System.Windows.Forms.Timer? _updateTimer;
    private EventWaitHandle? _quitSignal;
    private RegisteredWaitHandle? _quitWait;
    private NavigateRequest? _balloonTarget;

    // Every notification goes through here so a click opens what that notification was about.
    private void Balloon(int timeout, string text, ToolTipIcon icon, NavigateRequest? target = null)
    {
        _balloonTarget = target;
        _tray.ShowBalloonTip(timeout, "LightCrosshair", text, icon);
    }

    private void InitializeUpdates()
    {
        // The installer signals this once it is elevated and about to replace the files.
        _quitSignal = new(false, EventResetMode.AutoReset, Program.QuitEventName);
        _quitWait = ThreadPool.RegisterWaitForSingleObject(_quitSignal, (_, _) =>
        {
            try { if (IsHandleCreated) BeginInvoke(new Action(Close)); }
            catch (InvalidOperationException) { }
        }, null, Timeout.Infinite, executeOnlyOnce: true);
        var updates = _updates = new UpdateService(typeof(Form1).Assembly.GetName().Version!, UpdateService.DetectChannel(), AppPackage.IsPackaged);
        updates.Changed += OnUpdateChanged;
        if (AppPackage.IsPackaged) return; // The Store updates its own package.
        _updateTimer = new() { Interval = 60_000 };
        _updateTimer.Tick += async (_, _) =>
        {
            _updateTimer.Interval = 24 * 60 * 60 * 1000;
            try
            {
                await updates.AutoCheckAsync(Document.Settings.CheckForUpdates);
                if (_closing || !Document.Settings.CheckForUpdates || updates.PendingNotification(Document.LastNotifiedVersion) is not { } version) return;
                Balloon(5000, TextFor("UpdateAvailable", version), ToolTipIcon.Info, new() { Page = UiPages.Settings });
                await MutateAsync(next => { next.LastNotifiedVersion = version; return Task.FromResult<object?>(null); });
            }
            catch (Exception ex) { Program.LogError(ex, "Update check"); }
        };
        _updateTimer.Start();
    }

    private void OnUpdateChanged()
    {
        if (_closing || IsDisposed || _updates is not { } updates) return;
        var state = updates.Info.State;
        _updateItem.Available = updates.Available is not null;
        _updateItem.Enabled = state is not (UpdateState.Downloading or UpdateState.Installing);
        if (updates.Available is { } version) _updateItem.Text = TextFor("TrayUpdate", version);
        if (state == UpdateState.InstallFailed && Runtime.Update.State != UpdateState.InstallFailed)
            Balloon(5000, TextFor("UpdateFailed"), ToolTipIcon.Warning, new() { Page = UiPages.Settings });
        Runtime.Update = updates.Info; QueueRuntimeEvent();
    }

    // Tray entry; only ever runs because the user chose it.
    private void ApplyUpdate()
    {
        if (_updates is not { } updates) return;
        try
        {
            if (updates.Info.Action == UpdateAction.Install) _ = updates.InstallAsync();
            else if (updates.Info.Action == UpdateAction.Command) OpenSettings(new() { Page = UiPages.Settings });
            else { using var browser = Process.Start(new ProcessStartInfo(ContractInfo.ReleasesUrl) { UseShellExecute = true }); }
        }
        catch (Exception ex) { Program.LogError(ex, "Update"); }
    }

    private void DisposeUpdates()
    {
        _updateTimer?.Dispose(); _quitWait?.Unregister(null); _quitSignal?.Dispose();
    }
}