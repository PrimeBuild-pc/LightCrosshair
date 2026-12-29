using System.Runtime.InteropServices;
using LightCrosshair.Contracts;
using LightCrosshair.Core;

namespace LightCrosshair;

// Staying visible: re-assert the z-order after focus changes and warn once about exclusive fullscreen.
internal sealed partial class Form1
{
    private const int RunningD3DFullScreen = 3; // QUERY_USER_NOTIFICATION_STATE
    private int _focusGeneration;
    private (string Process, string Name)? _exclusiveNotice;

    // Some windows raise themselves shortly after taking focus, and games switch to fullscreen seconds after
    // their window appears. A few single calls after each focus change; nothing periodic.
    private async Task FollowUpFocusAsync()
    {
        int generation = ++_focusGeneration;
        foreach (var (wait, raise) in new[] { (250, true), (750, true), (4000, false), (10000, false) })
        {
            await Task.Delay(wait);
            if (generation != _focusGeneration || IsDisposed || _closing) return;
            if (raise && Visible) ReinforceTopmost();
            if (raise) _motionDots.Reinforce();
            if (wait > 250) CheckExclusiveFullscreen();
        }
    }

    // Only remembers the finding: Windows holds notifications back while a game is exclusive, so it is shown on leaving.
    private void CheckExclusiveFullscreen()
    {
        if (!_ready || _closing || !Runtime.CrosshairShown || _contextProcess is not { } process || Runtime.ForegroundProcess != process) return;
        if (SHQueryUserNotificationState(out int state) == 0 && ExclusiveGameName(Document, process, state) is { } name)
            _exclusiveNotice = (process, name);
    }

    // The game to warn about, or null: only configured or known games, only once, only for real D3D exclusive mode.
    internal static string? ExclusiveGameName(StoreDocument document, string process, int state) =>
        state != RunningD3DFullScreen || document.ExclusiveFullscreenNotified.Contains(process) ? null :
        document.GameProfiles.FirstOrDefault(g => g.ProcessName == process)?.Name ?? KnownGames.Entries.GetValueOrDefault(process);

    private async Task ShowExclusiveNoticeAsync(string foreground)
    {
        if (_exclusiveNotice is not { } notice || notice.Process == foreground) return;
        _exclusiveNotice = null;
        try
        {
            Balloon(8000, TextFor("ExclusiveFullscreen", notice.Name), ToolTipIcon.Info, new() { Page = UiPages.Settings });
            await MutateAsync(next =>
            {
                if (!next.ExclusiveFullscreenNotified.Contains(notice.Process)) next.ExclusiveFullscreenNotified.Add(notice.Process);
                return Task.FromResult<object?>(null);
            });
        }
        catch (Exception ex) { Program.LogError(ex, "Exclusive fullscreen notice"); }
    }

    [DllImport("shell32.dll")] private static extern int SHQueryUserNotificationState(out int state);
}
