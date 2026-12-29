using System.Diagnostics;
using System.Text.Json;
using LightCrosshair.Contracts;
using LightCrosshair.Core;

namespace LightCrosshair;

internal sealed partial class Form1 : LayeredWindow
{
    private readonly NotifyIcon _tray;
    private readonly ToolStripMenuItem _visibilityItem, _crosshairsItem, _openItem, _exitItem, _cleanupItem;
    internal readonly CoreStore Store = new(Program.DataRoot);
    internal StoreDocument Document = LegacyMigration.Defaults();
    internal RuntimeState Runtime = new() { CoreVersion = Program.Version };
    internal readonly LayerRenderer Renderer;
    internal CrosshairDesign? PreviewDesign;
    private string? _renderKey;
    private readonly MotionDots _motionDots = new();
    private CursorFollower? _follower;
    private int? _refreshRate;
    private bool _ready;
    internal bool CleanupRequested { get; private set; }
    internal Form1()
    {
        Renderer = new(Store.ImagesDirectory);
        var menu = TrayMenu.Create();
        menu.RightToLeft = CoreStrings.IsRightToLeft("auto") ? RightToLeft.Yes : RightToLeft.No;
        UserCleanup.Language = "auto";
        menu.Items.Add(_visibilityItem = TrayMenu.Item(CoreStrings.Get("auto", "HideCrosshair"), async (_, _) =>
        {
            try { await ToggleVisibilityAsync(); }
            catch (Exception ex) { Program.LogError(ex, "Toggle visibility"); }
        }));
        menu.Items.Add(_crosshairsItem = TrayMenu.Submenu(menu, CoreStrings.Get("auto", "TrayCrosshairs")));
        menu.Items.Add(_openItem = TrayMenu.Item(CoreStrings.Get("auto", "Open"), (_, _) => OpenSettings()));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(_exitItem = TrayMenu.Item(CoreStrings.Get("auto", "Exit"), (_, _) => Close()));
        var cleanup = TrayMenu.Item(CoreStrings.Get("auto", "TrayCleanup"), (_, _) =>
        {
            if (!_ready || _closing || !UserCleanup.Confirm()) return;
            CleanupRequested = true;
            Close();
        });
        menu.Items.Add(_cleanupItem = cleanup);
        // Filled only when the menu opens, so it costs nothing while the app sits in the tray.
        menu.Opening += (_, _) => FillCrosshairMenu();
        _updateItem = TrayMenu.Item("", (_, _) => ApplyUpdate());
        _updateItem.Available = false;
        menu.Items.Insert(3, _updateItem);
        _tray = new() { Icon = Icon.ExtractAssociatedIcon(Environment.ProcessPath!) ?? SystemIcons.Application, Text = "LightCrosshair", ContextMenuStrip = menu, Visible = true };
        _tray.DoubleClick += (_, _) => OpenSettings();
        _colors.StatusChanged += (revision, code) =>
        {
            if (IsDisposed || !IsHandleCreated) return;
            try { BeginInvoke(new Action(() =>
            {
                if (IsDisposed || revision != _colors.Revision) return;
                bool notify = code is not null && Runtime.DisplayColorsError != code;
                Runtime.DisplayColorsError = code; QueueRuntimeEvent();
                if (notify) Balloon(5000, TextFor(code == "restore_failed" ? "ColorsRestoreFailed" : "ColorsApplyFailed"), ToolTipIcon.Warning);
            })); }
            catch (InvalidOperationException) { }
        };
        _tray.BalloonTipClicked += (_, _) => OpenSettings(_balloonTarget ?? (Runtime.PendingSuggestion is null ? null : new() { Page = UiPages.Games, SuggestProcess = Runtime.PendingSuggestion.ProcessName }));
        DisplayChanged += OnDisplayChanged;
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged += SystemDisplayChanged;
    }
    protected override async void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        try
        {
            Document = await Store.LoadAsync();
            await _colors.RecoverAsync();
            if (IsDisposed) return;
            _ready = true; Runtime.ActiveCrosshairId = Document.Settings.DefaultCrosshairId;
            InitializeRuntime();
            InitializePipe();
            InitializeUpdates();
            if (Store.LoadError is not null)
            {
                string message = TextFor("LoadFailed");
                Balloon(5000, message, ToolTipIcon.Warning);
                Program.WriteLog("Load failure notification: " + message);
            }
            else if (Store.Recovered) Balloon(3000, TextFor("Recovered"), ToolTipIcon.Info);
        }
        catch (Exception ex) { Program.LogError(ex, "Load store"); Close(); }
    }
    private void SystemDisplayChanged(object? sender, EventArgs e)
    { if (!IsDisposed && IsHandleCreated) BeginInvoke(OnDisplayChanged); }
    private void OnDisplayChanged() { _renderKey = null; _refreshRate = null; _motionDots.Invalidate(); Runtime.Monitors.Clear(); RefreshContext(); CheckExclusiveFullscreen(); }
    internal void RefreshOverlay()
    {
        if (!_ready || IsDisposed) return;
        ApplyDisplayEffects();
        var settings = Document.Settings;
        // Preview and adjust mode always work on the profile's own crosshair.
        string? swapped = _adjusting ? null : _switching.Crosshair;
        var design = PreviewDesign ?? (swapped is null ? null : Document.Crosshairs.FirstOrDefault(d => d.Id == swapped)) ?? ActiveDesign();
        var game = _context?.Game;
        var adjust = _adjust is not null && _adjust.GameId == game?.Id ? _adjust : null;
        if (adjust is not null && PreviewDesign is null && adjust.CrosshairId == design.Id)
        {
            design = Validation.Copy(design);
            design.Scale = adjust.Scale; design.Opacity = adjust.Opacity;
        }
        bool visible = PreviewDesign is not null || _adjusting || ((_holdOverride ?? _manualVisibility ?? settings.CrosshairVisible) &&
            (_context?.Game is not null || !settings.ShowOnlyInConfiguredGames) && !_recording && !_switching.Hidden);
        Runtime.CrosshairShown = visible; Runtime.PreviewActive = PreviewDesign is not null;
        RefreshMotionDots();
        if (!visible) { _follower?.Stop(); Hide(); return; }
        // Centered on the game's window when its profile asks for it, on the chosen monitor otherwise.
        Rectangle? window = _gameWindow?.ClientArea;
        Rectangle area = window ?? OverlayMonitorSelector.ResolveBounds(settings.MonitorDeviceName);
        Rectangle screen = window is null ? area : Screen.FromRectangle(area).Bounds;
        Rectangle geometry = Renderer.Bounds(design);
        Size offset = new(adjust?.OffsetX ?? game?.OffsetX ?? settings.OffsetX, adjust?.OffsetY ?? game?.OffsetY ?? settings.OffsetY);
        // Adjust mode nudges around the center, so following pauses there.
        bool follow = game?.FollowCursor == true && !_adjusting;
        Point origin = follow ? Cursor.Position + offset : new Point(area.Left + area.Width / 2, area.Top + area.Height / 2) + offset;
        Rectangle bounds = new(origin.X + geometry.X, origin.Y + geometry.Y, geometry.Width, geometry.Height);
        string key = JsonSerializer.Serialize(design, ContractJson.Options) + (follow ? bounds.Size.ToString() : bounds.ToString());
        if (key != _renderKey)
        {
            Present(bounds, g => Renderer.Draw(g, design, geometry.Size, new(-geometry.X, -geometry.Y)));
            _renderKey = key;
        }
        if (!Visible) Show();
        ReinforceTopmost();
        if (follow)
        {
            _refreshRate ??= CursorFollower.RefreshRate((window is null ? Screen.FromRectangle(area) : Screen.FromPoint(Cursor.Position)).DeviceName);
            (_follower ??= new(Handle)).Start(new(offset.Width + geometry.X, offset.Height + geometry.Y), _refreshRate.Value);
        }
        else _follower?.Stop();
        ShowAdjustLabel(bounds, screen);
    }
    // Independent of the show/hide shortcut: the dots are not the crosshair. Games-only and recording rules apply.
    private void RefreshMotionDots()
    {
        var settings = Document.Settings;
        if (settings.MotionDots.Enabled && (_context?.Game is not null || !settings.ShowOnlyInConfiguredGames) && !_recording)
            _motionDots.Show(_gameWindow?.ClientArea ?? OverlayMonitorSelector.ResolveBounds(settings.MonitorDeviceName), settings.MotionDots);
        else _motionDots.Hide();
    }
    private void OpenSettings(NavigateRequest? navigate = null)
    {
        if (_pipe?.IsConnected == true) { _pipe.Publish(IpcEvents.FocusRequested, navigate); return; }
        string path = Path.Combine(AppContext.BaseDirectory, ContractInfo.UiExeName);
        try
        {
            if (File.Exists(path))
            {
                var start = new ProcessStartInfo(path) { UseShellExecute = false };
                if (navigate is not null)
                {
                    start.ArgumentList.Add("--page"); start.ArgumentList.Add(navigate.Page);
                    if (navigate.SuggestProcess is not null) { start.ArgumentList.Add("--suggest"); start.ArgumentList.Add(navigate.SuggestProcess); }
                }
                UiLaunch.Start(start, UiLaunch.ReducePriority(_context?.Game is not null, UiLaunch.ForegroundIsFullscreen()));
            }
            else Balloon(3000, TextFor("MissingUi"), ToolTipIcon.Info);
        }
        catch (Exception ex) { Program.LogError(ex, "Open settings"); }
    }
    private string TextFor(string key, params object[] args) => CoreStrings.Get(Document.Settings.Language, key, args);
    private void FillCrosshairMenu()
    {
        var items = _crosshairsItem.DropDownItems;
        var old = items.Cast<ToolStripItem>().ToArray();
        items.Clear();
        foreach (var item in old) item.Dispose();
        _crosshairsItem.Enabled = _ready;
        if (!_ready) return;
        foreach (var design in CrosshairCycling.MenuChoices(Document, Runtime.ActiveCrosshairId))
        {
            string id = design.Id;
            var item = TrayMenu.Item(design.Name.Replace("&", "&&"), async (_, _) =>
            {
                try { await SelectCrosshairAsync(id); }
                catch (Exception ex) { Program.LogError(ex, "Select crosshair"); }
            });
            item.Checked = id == Runtime.ActiveCrosshairId;
            items.Add(item);
        }
    }
    private void UpdateTrayText()
    {
        _visibilityItem.Text = TextFor(Document.Settings.CrosshairVisible ? "HideCrosshair" : "ShowCrosshair");
        _crosshairsItem.Text = TextFor("TrayCrosshairs");
        _openItem.Text = TextFor("Open"); _exitItem.Text = TextFor("Exit");
        if (_updates?.Available is { } update) _updateItem.Text = TextFor("TrayUpdate", update);
        UserCleanup.Language = Document.Settings.Language;
        _cleanupItem.Text = UserCleanup.Title;
        _crosshairsItem.DropDown.RightToLeft = _tray.ContextMenuStrip!.RightToLeft = CoreStrings.IsRightToLeft(Document.Settings.Language) ? RightToLeft.Yes : RightToLeft.No;
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= SystemDisplayChanged;
            _previewTimeout?.Cancel(); _previewTimeout?.Dispose(); _pipe?.Dispose(); _commands?.Dispose();
            _renders.Dispose();
            DisposeUpdates();
            _captureTimer?.Dispose();
            _recordingTimer?.Dispose(); _input?.Dispose(); HotkeyManager.Instance.UnregisterAll();
            _foreground?.Dispose(); _fps.Dispose();
            _follower?.Dispose(); _motionDots.Dispose();
            _gameWindow?.Dispose(); _adjustTimer?.Dispose(); _adjustLabel?.Dispose();
            _tray.Visible = false; _tray.ContextMenuStrip?.Dispose(); _tray.Icon?.Dispose(); _tray.Dispose();
        }
        base.Dispose(disposing);
    }
}
