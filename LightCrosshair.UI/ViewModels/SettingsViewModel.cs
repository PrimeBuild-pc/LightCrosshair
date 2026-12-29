using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LightCrosshair.UI.Core;
using LightCrosshair.UI.Localization;
using LightCrosshair.UI.Services;
using LightCrosshair.UI;

namespace LightCrosshair.UI.ViewModels;

public sealed class MonitorChoice
{
    public string DeviceName { get; init; } = "";
    public string Label { get; init; } = "";

    public override string ToString() => Label;
}

public sealed class LanguageOption
{
    public required string Id { get; init; }
    public required string LabelKey { get; init; }

    public override string ToString() => Loc.Instance[LabelKey];
}

public sealed partial class SettingsViewModel : ObservableObject
{
    private readonly ICoreClient _core;
    private readonly DisplayColorsPreview _colorPreview;
    private readonly IUiServices _ui;
    private UpdateInfo _update = new();
    private readonly TimeSpan _debounce;
    private AppSettings _settings = new();
    private bool _suspend;
    private int _saveGeneration;
    private int _savedGeneration;
    private Task _pending = Task.CompletedTask;

    public SettingsViewModel(ICoreClient core, IUiServices ui, TimeSpan? debounce = null, bool? packaged = null)
    {
        IsPackaged = packaged ?? AppPackage.IsPackaged;
        _core = core;
        _colorPreview = new(core);
        _colorPreview.Failed += () => Error = ErrorText.For(null);
        _ui = ui;
        Loc.Instance.Changed += (_, _) => OnPropertyChanged(nameof(NvidiaColorReason));
        _debounce = debounce ?? TimeSpan.FromMilliseconds(200);
        VersionLabel = AppVersion.Display;
        Loc.Instance.Changed += (_, _) =>
        {
            RebuildMonitorChoices();
            OnPropertyChanged(nameof(VersionText));
            OnPropertyChanged(nameof(UpdateMessage));
            OnPropertyChanged(nameof(UpdateButtonText));
        };
    }

    public ObservableCollection<MonitorChoice> MonitorChoices { get; } = new();
    public ObservableCollection<MonitorChoice> FpsMonitorChoices { get; } = new();

    public string VersionText => Loc.Instance.Format("Settings_Version", VersionLabel);

    public IReadOnlyList<LanguageOption> Languages { get; } =
    [
        new() { Id = "auto", LabelKey = "Settings_LangAuto" },
        // Native names: a key missing from the resources is shown as written.
        new() { Id = "en", LabelKey = "English" },
        new() { Id = "vi", LabelKey = "Tiếng Việt" },
        new() { Id = "zh-Hant", LabelKey = "繁體中文" },
        new() { Id = "zh-Hans", LabelKey = "简体中文" },
        new() { Id = "ru", LabelKey = "Русский" },
        new() { Id = "fr", LabelKey = "Français" },
        new() { Id = "de", LabelKey = "Deutsch" },
        new() { Id = "he", LabelKey = "עברית" },
        new() { Id = "ko", LabelKey = "한국어" },
        new() { Id = "es", LabelKey = "Español" },
        new() { Id = "ja", LabelKey = "日本語" },
        new() { Id = "pl", LabelKey = "Polski" },
        new() { Id = "pt-BR", LabelKey = "Português (Brasil)" },
        new() { Id = "tr", LabelKey = "Türkçe" },
        new() { Id = "ar", LabelKey = "العربية" },
        new() { Id = "id", LabelKey = "Bahasa Indonesia" },
        new() { Id = "it", LabelKey = "Italiano" },
        new() { Id = "fa", LabelKey = "فارسی" },
        new() { Id = "hu", LabelKey = "Magyar" },
        new() { Id = "uk", LabelKey = "Українська" },
    ];

    public string VersionLabel { get; }

    /// <summary>Store (MSIX) build: the Store updates the app and Windows owns the startup task.</summary>
    public bool IsPackaged { get; }
    public bool ShowUpdates => !IsPackaged;

    [ObservableProperty] private string _error = "";

    public bool Checking => _update.State == UpdateState.Checking;
    /// <summary>A newer release is known: shown at the top of the page.</summary>
    public bool HasUpdate => !IsPackaged && _update.State is UpdateState.Available or UpdateState.Downloading or UpdateState.Installing or UpdateState.InstallFailed;
    /// <summary>A Chocolatey install is updated with the command shown in the message, not with a button.</summary>
    public bool ShowUpdateButton => HasUpdate && _update.Action != UpdateAction.Command;
    public bool CanUpdate => _update.State is UpdateState.Available or UpdateState.InstallFailed;
    public string UpdateButtonText => Loc.Instance[_update.Action == UpdateAction.Install ? "Settings_UpdateNow" : "Settings_OpenDownload"];
    public string UpdateMessage => _update.State switch
    {
        UpdateState.Checking => Loc.Instance["Settings_Checking"],
        UpdateState.UpToDate => Loc.Instance.Format("Settings_UpToDate", AppVersion.Display),
        UpdateState.LocalNewer => Loc.Instance.Format("Settings_LocalNewer", AppVersion.Display, _update.Version ?? ""),
        UpdateState.CheckFailed => Loc.Instance["Settings_CheckFailed"],
        UpdateState.Available => Loc.Instance.Format("Settings_UpdateAvailable", _update.Version ?? "")
            + (_update.Action == UpdateAction.Command ? " " + Loc.Instance.Format("Settings_UpdateCommand", "choco upgrade lightcrosshair") : ""),
        UpdateState.Downloading => Loc.Instance["Settings_Downloading"],
        UpdateState.Installing => Loc.Instance["Settings_Installing"],
        UpdateState.InstallFailed => Loc.Instance["Settings_InstallFailed"],
        _ => "",
    };
    [ObservableProperty] private IReadOnlyList<MonitorInfo> _monitors = [];

    [ObservableProperty] private string _displayColorsMessage = "";
    [ObservableProperty] private bool _zoomFailed;
    public bool NvidiaColorSupported { get; private set; }
    private GpuCapabilities _gpu = new();
    public string NvidiaColorReason => GpuCapabilityText.For(_gpu.NvidiaDigitalVibrance, _gpu.NvidiaDigitalVibranceReason, "Games_ReasonNvidiaColor");
    public void ApplyRuntime(RuntimeState runtime)
    {
        ZoomFailed = runtime.ZoomFailed;
        DisplayColorsMessage = DisplayColorText.For(runtime.DisplayColorsError);
        NvidiaColorSupported = runtime.Gpu.NvidiaDigitalVibrance; OnPropertyChanged(nameof(NvidiaColorSupported));
        _gpu = runtime.Gpu; OnPropertyChanged(nameof(NvidiaColorReason));
        _update = runtime.Update;
        foreach (var name in new[] { nameof(Checking), nameof(HasUpdate), nameof(ShowUpdateButton), nameof(CanUpdate), nameof(UpdateButtonText), nameof(UpdateMessage) }) OnPropertyChanged(name);
    }
    public bool UseColors { get => _settings.DisplayColorsEnabled; set { _settings.DisplayColorsEnabled = value; _settings.DisplayColors ??= new(); OnPropertyChanged(); Touch(); } }
    private DisplayColorSettings Colors() => _settings.DisplayColors ??= new();
    public int Gamma { get => _settings.DisplayColors?.Gamma ?? 100; set { Colors().Gamma = value; ColorTouched(); } }
    public int Contrast { get => _settings.DisplayColors?.Contrast ?? 100; set { Colors().Contrast = value; ColorTouched(); } }
    public int Brightness { get => _settings.DisplayColors?.Brightness ?? 100; set { Colors().Brightness = value; ColorTouched(); } }
    public int Vibrance { get => _settings.DisplayColors?.Vibrance ?? 50; set { Colors().Vibrance = value; ColorTouched(); } }
    public int NvidiaVibrance { get => _settings.DisplayColors?.NvidiaDigitalVibrance ?? 50; set { Colors().NvidiaDigitalVibrance = value; ColorTouched(); } }
    private void ColorTouched() { Touch(); NotifyColors(); if (UseColors) _colorPreview.Update(Colors()); }
    private void NotifyColors() { foreach (var name in new[] { nameof(NvidiaVibrance), nameof(UseColors), nameof(Gamma), nameof(Contrast), nameof(Brightness), nameof(Vibrance) }) OnPropertyChanged(name); }
    [RelayCommand] private void ApplyLook(string look) { _settings.DisplayColors = ColorLooks.For(look); ColorTouched(); }
    [RelayCommand] private void Compare(bool original) => _ = _colorPreview.CompareAsync(original);
    [RelayCommand] private void BeginColors() => _colorPreview.Begin();
    [RelayCommand] private async Task EndColorsAsync() { await FlushAsync(); await _colorPreview.EndAsync(); }

    public string Language { get => _settings.Language; set { if (_settings.Language == value) return; _settings.Language = value; Loc.Instance.Apply(value); OnPropertyChanged(); Touch(); } }
    public string? MonitorDeviceName
    {
        get => _settings.MonitorDeviceName ?? Monitors.FirstOrDefault(item => item.IsPrimary)?.DeviceName ?? "";
        set
        {
            var primary = Monitors.FirstOrDefault(item => item.IsPrimary)?.DeviceName;
            var next = string.IsNullOrEmpty(value) || value == primary ? null : value;
            if (_settings.MonitorDeviceName == next) return;
            _settings.MonitorDeviceName = next;
            OnPropertyChanged();
            Touch();
        }
    }
    public int OffsetX { get => _settings.OffsetX; set { if (_settings.OffsetX == value) return; _settings.OffsetX = value; OnPropertyChanged(); Touch(); } }
    public int OffsetY { get => _settings.OffsetY; set { if (_settings.OffsetY == value) return; _settings.OffsetY = value; OnPropertyChanged(); Touch(); } }
    public double ZoomLevel { get => _settings.Zoom.Level; set { value = Math.Round(value, 1); if (_settings.Zoom.Level == value) return; _settings.Zoom.Level = value; OnPropertyChanged(); Touch(); } }
    public bool ZoomSmooth { get => _settings.Zoom.Smooth; set { if (_settings.Zoom.Smooth == value) return; _settings.Zoom.Smooth = value; OnPropertyChanged(); Touch(); } }
    public int BoostStrength { get => _settings.DarkBoost.Strength; set { if (_settings.DarkBoost.Strength == value) return; _settings.DarkBoost.Strength = value; OnPropertyChanged(); Touch(); } }
    public DarkBoostTint BoostTint { get => _settings.DarkBoost.Tint; set { if (_settings.DarkBoost.Tint == value) return; _settings.DarkBoost.Tint = value; OnPropertyChanged(); Touch(); } }
    public bool ShowOnlyInConfiguredGames { get => _settings.ShowOnlyInConfiguredGames; set { if (_settings.ShowOnlyInConfiguredGames == value) return; _settings.ShowOnlyInConfiguredGames = value; OnPropertyChanged(); Touch(); } }
    public bool HideDuringScreenRecording { get => _settings.HideDuringScreenRecording; set { if (_settings.HideDuringScreenRecording == value) return; _settings.HideDuringScreenRecording = value; OnPropertyChanged(); Touch(); } }
    public bool StartWithWindows { get => _settings.StartWithWindows; set { if (_settings.StartWithWindows == value) return; _settings.StartWithWindows = value; OnPropertyChanged(); Touch(); } }
    public bool SuggestKnownGames { get => _settings.SuggestKnownGames; set { if (_settings.SuggestKnownGames == value) return; _settings.SuggestKnownGames = value; OnPropertyChanged(); Touch(); } }
    public bool FpsEnabled { get => _settings.FpsOverlay.Enabled; set { if (_settings.FpsOverlay.Enabled == value) return; _settings.FpsOverlay.Enabled = value; OnPropertyChanged(); Touch(); } }
    public string FpsMonitor { get => _settings.FpsOverlay.MonitorDeviceName ?? ""; set { var next = string.IsNullOrEmpty(value) ? null : value; if (_settings.FpsOverlay.MonitorDeviceName == next) return; _settings.FpsOverlay.MonitorDeviceName = next; OnPropertyChanged(); Touch(); } }
    public bool MotionDotsEnabled { get => _settings.MotionDots.Enabled; set { if (_settings.MotionDots.Enabled == value) return; _settings.MotionDots.Enabled = value; OnPropertyChanged(); Touch(); } }
    public MotionDotsLayout MotionDotsLayout { get => _settings.MotionDots.Layout; set { if (_settings.MotionDots.Layout == value) return; _settings.MotionDots.Layout = value; OnPropertyChanged(); Touch(); } }
    public int MotionDotsSize { get => _settings.MotionDots.Size; set { if (_settings.MotionDots.Size == value) return; _settings.MotionDots.Size = value; OnPropertyChanged(); Touch(); } }
    public int MotionDotsOpacity { get => _settings.MotionDots.Opacity; set { if (_settings.MotionDots.Opacity == value) return; _settings.MotionDots.Opacity = value; OnPropertyChanged(); Touch(); } }
    public int FpsOffsetX { get => _settings.FpsOverlay.OffsetX; set { if (_settings.FpsOverlay.OffsetX == value) return; _settings.FpsOverlay.OffsetX = value; OnPropertyChanged(); Touch(); } }
    public int FpsOffsetY { get => _settings.FpsOverlay.OffsetY; set { if (_settings.FpsOverlay.OffsetY == value) return; _settings.FpsOverlay.OffsetY = value; OnPropertyChanged(); Touch(); } }
    public double FpsScale { get => _settings.FpsOverlay.Scale; set { if (_settings.FpsOverlay.Scale == value) return; _settings.FpsOverlay.Scale = value; OnPropertyChanged(); Touch(); } }
    public bool ShowFrametime { get => _settings.FpsOverlay.ShowFrametime; set { if (_settings.FpsOverlay.ShowFrametime == value) return; _settings.FpsOverlay.ShowFrametime = value; OnPropertyChanged(); Touch(); } }
    public bool Show1PercentLow { get => _settings.FpsOverlay.Show1PercentLow; set { if (_settings.FpsOverlay.Show1PercentLow == value) return; _settings.FpsOverlay.Show1PercentLow = value; OnPropertyChanged(); Touch(); } }
    public bool ShowFrametimeGraph { get => _settings.FpsOverlay.ShowFrametimeGraph; set { if (_settings.FpsOverlay.ShowFrametimeGraph == value) return; _settings.FpsOverlay.ShowFrametimeGraph = value; OnPropertyChanged(); Touch(); } }
    public string TextColor { get => _settings.FpsOverlay.TextColor; set => SetColor(value, color => _settings.FpsOverlay.TextColor = color, nameof(TextColor), () => _settings.FpsOverlay.TextColor); }
    public string BackgroundColor { get => _settings.FpsOverlay.BackgroundColor; set => SetColor(value, color => _settings.FpsOverlay.BackgroundColor = color, nameof(BackgroundColor), () => _settings.FpsOverlay.BackgroundColor); }
    public double BackgroundOpacityPercent { get => _settings.FpsOverlay.BackgroundOpacity * 100; set { var next = Math.Clamp(value, 0, 100) / 100.0; if (_settings.FpsOverlay.BackgroundOpacity == next) return; _settings.FpsOverlay.BackgroundOpacity = next; OnPropertyChanged(); Touch(); } }
    public bool UseGraphColor
    {
        get => _settings.FpsOverlay.GraphColor != null;
        set { if (UseGraphColor == value) return; _settings.FpsOverlay.GraphColor = value ? _settings.FpsOverlay.TextColor : null; OnPropertyChanged(); OnPropertyChanged(nameof(GraphColor)); Touch(); }
    }
    public string GraphColor { get => _settings.FpsOverlay.GraphColor ?? _settings.FpsOverlay.TextColor; set => SetColor(value, color => _settings.FpsOverlay.GraphColor = color, nameof(GraphColor), () => _settings.FpsOverlay.GraphColor ?? ""); }
    public bool CloseButtonExits { get => _settings.CloseButtonExits; set { if (_settings.CloseButtonExits == value) return; _settings.CloseButtonExits = value; OnPropertyChanged(); OnPropertyChanged(nameof(CloseKeepsRunning)); Touch(); } }
    public bool CloseKeepsRunning { get => !CloseButtonExits; set => CloseButtonExits = !value; }
    public bool CheckForUpdates { get => _settings.CheckForUpdates; set { if (_settings.CheckForUpdates == value) return; _settings.CheckForUpdates = value; OnPropertyChanged(); Touch(); } }

    public int MonitorWidth => Monitors.FirstOrDefault(item => item.DeviceName == _settings.MonitorDeviceName)?.Width
        ?? Monitors.FirstOrDefault(item => item.IsPrimary)?.Width ?? 1920;
    public int MonitorHeight => Monitors.FirstOrDefault(item => item.DeviceName == _settings.MonitorDeviceName)?.Height
        ?? Monitors.FirstOrDefault(item => item.IsPrimary)?.Height ?? 1080;

    public void Apply(Snapshot snapshot)
    {
        if (_saveGeneration != _savedGeneration) return;
        _suspend = true;
        _settings = JsonClone.Clone(snapshot.Store.Settings);
        Monitors = snapshot.Runtime.Monitors;
        ApplyRuntime(snapshot.Runtime);
        RebuildMonitorChoices();
        Loc.Instance.Apply(_settings.Language);
        NotifyAll();
        _suspend = false;
    }

    public Task FlushAsync() => _pending;

    // The Core checks and installs; the UI only asks and shows RuntimeState.Update.
    [RelayCommand]
    private async Task CheckUpdatesAsync()
    {
        if (Checking || IsPackaged) return;
        try { await _core.CheckForUpdatesAsync().ConfigureAwait(true); }
        catch (CoreException ex) { Error = ErrorText.For(ex.Code); }
        catch (Exception) { Error = ErrorText.For(null); }
    }

    [RelayCommand]
    private async Task UpdateNowAsync()
    {
        if (!CanUpdate || IsPackaged) return;
        // The page is opened here: this window is in the foreground, the Core is not.
        if (_update.Action != UpdateAction.Install) { _ui.OpenUrl(ContractInfo.ReleasesUrl); return; }
        try { await _core.InstallUpdateAsync().ConfigureAwait(true); }
        catch (CoreException ex) { Error = ErrorText.For(ex.Code); }
        catch (Exception) { Error = ErrorText.For(null); }
    }

    [RelayCommand]
    private async Task ExitAsync()
    {
        var ok = await _ui.ConfirmAsync(Loc.Instance["Exit_Title"], Loc.Instance["Exit_Message"], Loc.Instance["Settings_Exit"]).ConfigureAwait(true);
        if (!ok) return;
        try { await _core.QuitAsync().ConfigureAwait(true); }
        catch (CoreException ex) { Error = ErrorText.For(ex.Code); return; }
        catch (Exception) { Error = ErrorText.For(null); return; }
        ShutdownApp();
    }

    /// <summary>Window close button with "Exit LightCrosshair": quit Core, then the UI, without asking (the user chose it).</summary>
    public async Task QuitFromCloseButtonAsync()
    {
        await FlushAsync().ConfigureAwait(true);
        try { await _core.QuitAsync().ConfigureAwait(true); }
        catch (Exception) { /* Core already gone or unreachable: closing the window must still exit. */ }
        ShutdownApp();
    }

    internal Action ShutdownApp { get; set; } = () =>
    {
        if (System.Windows.Application.Current?.MainWindow is MainWindow window)
            window.AllowClose();
        System.Windows.Application.Current?.Shutdown();
    };

    [RelayCommand]
    private void OpenWebsite() => _ui.OpenUrl("https://primebuild.website/");

    [RelayCommand]
    private void OpenSource() => _ui.OpenUrl("https://github.com/PrimeBuild-pc/LightCrosshair");

    [RelayCommand]
    private void OpenCompatibility() => _ui.OpenUrl(ContractInfo.CompatibilityUrl);

    private void SetColor(string value, Action<string> apply, string propertyName, Func<string> current)
    {
        var hex = StudioViewModel.NormalizeHex(value);
        if (hex == null || hex == current()) return;
        apply(hex);
        OnPropertyChanged(propertyName);
        Touch();
    }

    private void Touch()
    {
        if (_suspend) return;
        var generation = ++_saveGeneration;
        _pending = SaveAsync(generation);
    }

    private async Task SaveAsync(int generation)
    {
        try
        {
            if (_debounce > TimeSpan.Zero)
                await Task.Delay(_debounce).ConfigureAwait(true);
            if (generation != _saveGeneration) return;
            var saved = await _core.SaveSettingsAsync(JsonClone.Clone(_settings)).ConfigureAwait(true);
            _savedGeneration = generation;
            if (generation == _saveGeneration)
            {
                _suspend = true;
                _settings = saved;
                NotifyAll();
                _suspend = false;
            }
        }
        catch (CoreException ex) { Error = ErrorText.For(ex.Code); }
        catch (Exception) { Error = ErrorText.For(null); }
    }

    private void RebuildMonitorChoices()
    {
        MonitorChoices.Clear();
        for (var i = 0; i < Monitors.Count; i++)
        {
            var monitor = Monitors[i];
            MonitorChoices.Add(new MonitorChoice
            {
                DeviceName = monitor.DeviceName,
                Label = MonitorLabels.Format(monitor.FriendlyName, MonitorLabels.Number(monitor.DeviceName, i), monitor.IsPrimary),
            });
        }
        FpsMonitorChoices.Clear();
        FpsMonitorChoices.Add(new MonitorChoice { DeviceName = "", Label = Loc.Instance["Settings_SameMonitor"] });
        for (var i = 0; i < Monitors.Count; i++)
        {
            var monitor = Monitors[i];
            FpsMonitorChoices.Add(new MonitorChoice
            {
                DeviceName = monitor.DeviceName,
                Label = MonitorLabels.Format(monitor.FriendlyName, MonitorLabels.Number(monitor.DeviceName, i), monitor.IsPrimary),
            });
        }
    }

    private void NotifyAll()
    {
        NotifyColors();
        foreach (var name in new[]
        {
            nameof(Language), nameof(MonitorDeviceName), nameof(OffsetX), nameof(OffsetY), nameof(ShowOnlyInConfiguredGames),
            nameof(HideDuringScreenRecording), nameof(StartWithWindows), nameof(SuggestKnownGames), nameof(FpsEnabled),
            nameof(FpsMonitor), nameof(FpsOffsetX), nameof(FpsOffsetY), nameof(FpsScale), nameof(ShowFrametime),
            nameof(Show1PercentLow), nameof(ShowFrametimeGraph), nameof(TextColor), nameof(BackgroundColor), nameof(BackgroundOpacityPercent),
            nameof(CheckForUpdates), nameof(MonitorWidth), nameof(MonitorHeight), nameof(UseGraphColor), nameof(GraphColor),
            nameof(CloseButtonExits), nameof(CloseKeepsRunning), nameof(ZoomLevel), nameof(ZoomSmooth), nameof(BoostStrength), nameof(BoostTint),
            nameof(MotionDotsEnabled), nameof(MotionDotsLayout), nameof(MotionDotsSize), nameof(MotionDotsOpacity),
        })
            OnPropertyChanged(name);
    }
}

public static class AppVersion
{
    public static string Display
    {
        get
        {
            var version = typeof(AppVersion).Assembly.GetName().Version;
            if (version == null) return "2.0.1";
            return new Version(version.Major, version.Minor, version.Build < 0 ? 0 : version.Build).ToString();
        }
    }
}
