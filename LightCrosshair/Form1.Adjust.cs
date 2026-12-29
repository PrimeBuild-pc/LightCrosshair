using LightCrosshair.Contracts;
using LightCrosshair.Core;

namespace LightCrosshair;

internal sealed partial class Form1
{
    private const int AdjustHotkeyId = 9008, AdjustKeyFirstId = 9100;
    private static readonly (Keys Key, int Modifiers, bool Repeat)[] AdjustKeys =
    [
        (Keys.Left, 0, true), (Keys.Right, 0, true), (Keys.Up, 0, true), (Keys.Down, 0, true),
        (Keys.Left, HotkeyManager.MOD_SHIFT, true), (Keys.Right, HotkeyManager.MOD_SHIFT, true),
        (Keys.Up, HotkeyManager.MOD_SHIFT, true), (Keys.Down, HotkeyManager.MOD_SHIFT, true),
        (Keys.PageUp, 0, true), (Keys.PageDown, 0, true), (Keys.Insert, 0, true), (Keys.Delete, 0, true),
        (Keys.Home, 0, false), (Keys.Escape, 0, false),
    ];
    // _adjust outlives adjust mode until its values are stored, so the overlay never jumps back in between.
    private AdjustSession? _adjust;
    private bool _adjusting;
    private System.Windows.Forms.Timer? _adjustTimer;
    private AdjustLabel? _adjustLabel;
    private GameWindowTracker? _gameWindow;

    private CrosshairDesign ActiveDesign() => Document.Crosshairs.FirstOrDefault(d => d.Id == Runtime.ActiveCrosshairId)
        ?? Document.Crosshairs.First(d => d.Id == Document.Settings.DefaultCrosshairId);

    private void ToggleAdjust()
    {
        if (_adjusting) { _ = FinishAdjustAsync(); return; }
        if (_context is null || _closing) return;
        var design = ActiveDesign();
        var game = _context.Game;
        var current = _adjust?.CrosshairId == design.Id && _adjust.GameId == game?.Id ? _adjust : null;
        _adjust = new(design.Id, game?.Id,
            current?.OffsetX ?? game?.OffsetX ?? Document.Settings.OffsetX,
            current?.OffsetY ?? game?.OffsetY ?? Document.Settings.OffsetY,
            current?.Scale ?? design.Scale, current?.Opacity ?? design.Opacity);
        _adjusting = true;
        RegisterAdjustKeys();
        _adjustTimer = new() { Interval = 30000 };
        _adjustTimer.Tick += (_, _) => _ = FinishAdjustAsync();
        _adjustTimer.Start();
        RefreshOverlay(); QueueRuntimeEvent();
    }
    // Registered (and so consumed) only while adjusting. A key another binding or application holds is left to it.
    private void RegisterAdjustKeys()
    {
        for (int i = 0; i < AdjustKeys.Length; i++)
        {
            var (key, modifiers, repeat) = AdjustKeys[i];
            HotkeyManager.Instance.UnregisterHotkey(AdjustKeyFirstId + i);
            HotkeyManager.Instance.RegisterHotkeyWithId(AdjustKeyFirstId + i, modifiers, (int)key, repeat);
        }
    }
    private bool HandleAdjustKey(int id)
    {
        int index = id - AdjustKeyFirstId;
        if (index < 0 || index >= AdjustKeys.Length) return false;
        if (!_adjusting || _adjust is null) return true;
        var (key, modifiers, _) = AdjustKeys[index];
        if (key == Keys.Escape) { _ = FinishAdjustAsync(); return true; }
        _adjustTimer?.Stop(); _adjustTimer?.Start();
        _adjust.Press(key, modifiers != 0);
        RefreshOverlay(); QueueRuntimeEvent();
        return true;
    }
    private async Task FinishAdjustAsync()
    {
        if (!_adjusting || _adjust is not { } session) return;
        _adjusting = false;
        _adjustTimer?.Dispose(); _adjustTimer = null;
        _adjustLabel?.Close(); _adjustLabel = null;
        for (int i = 0; i < AdjustKeys.Length; i++) HotkeyManager.Instance.UnregisterHotkey(AdjustKeyFirstId + i);
        try
        {
            if (session.Changed)
                await MutateAsync(next => { session.Commit(next); return Task.FromResult<object?>(null); });
        }
        catch (Exception ex) { Program.LogError(ex, "Store adjusted crosshair"); }
        finally
        {
            if (_adjust == session && !_adjusting) _adjust = null;
            RefreshOverlay(); QueueRuntimeEvent();
        }
    }
    private void ShowAdjustLabel(Rectangle crosshair, Rectangle screen)
    {
        if (!_adjusting || _adjust is null) return;
        _adjustLabel ??= new();
        string language = Document.Settings.Language;
        string text = TextFor("AdjustValues", _adjust.OffsetX, _adjust.OffsetY, (int)Math.Round(_adjust.Scale * 100), (int)Math.Round(_adjust.Opacity * 100))
            + Environment.NewLine + TextFor("AdjustHelp");
        _adjustLabel.ShowText(text, CoreStrings.IsRightToLeft(language), crosshair, screen, DeviceDpi);
    }
}
