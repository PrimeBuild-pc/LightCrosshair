using System.Text.Json.Serialization;

namespace LightCrosshair.Contracts;

// Colors are "#RRGGBB" strings. Transparency is expressed only through Opacity (0..1).
// Geometry is in physical screen pixels at the crosshair's monitor (pixel-perfect, no DPI scaling).

public enum LayerKind
{
    /// <summary>Up to four arms around the center. Arms + Rotation 45 = X; Arms without Top = T.</summary>
    Arms,
    /// <summary>Filled circle of diameter Length.</summary>
    Dot,
    /// <summary>Circle outline: outer diameter Length, stroke Thickness.</summary>
    Ring,
    /// <summary>Square outline: side Length, stroke Thickness. Gap > 0 cuts the middle of each side (corner brackets).</summary>
    Box,
    /// <summary>PNG from the images folder, centered, scaled by ImageScale.</summary>
    Image,
    /// <summary>A "^" with a right-angle tip pointing at the center: each leg spans Length sideways and down, stroke Thickness, tip Gap below the center. Rotation 180 = inverted.</summary>
    Chevron,
}

[Flags]
public enum ArmMask
{
    None = 0,
    Top = 1,
    Right = 2,
    Bottom = 4,
    Left = 8,
    All = Top | Right | Bottom | Left,
}

public sealed class CrosshairLayer
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "";
    public LayerKind Kind { get; set; } = LayerKind.Arms;
    public bool Visible { get; set; } = true;

    public string Color { get; set; } = "#FFFFFF";
    public double Opacity { get; set; } = 1.0;

    public int OffsetX { get; set; }
    public int OffsetY { get; set; }
    /// <summary>Degrees, clockwise.</summary>
    public double Rotation { get; set; }

    /// <summary>Arms: arm length. Dot: diameter. Ring: outer diameter. Box: side. Chevron: width of each leg. Range 1..256.</summary>
    public int Length { get; set; } = 8;
    /// <summary>Arms: arm width. Ring/Box/Chevron: stroke. Ignored for Dot/Image. Range 1..64.</summary>
    public int Thickness { get; set; } = 2;
    /// <summary>Arms: distance from center to arm start. Box: cut in the middle of each side. Chevron: distance from center to tip. Range 0..128.</summary>
    public int Gap { get; set; } = 4;
    public ArmMask Arms { get; set; } = ArmMask.All;

    /// <summary>Box and Ring only: interior fill "#RRGGBB" drawn beneath the stroke; null = unfilled. Uses the layer Opacity.</summary>
    public string? FillColor { get; set; }

    public bool Outline { get; set; }
    /// <summary>Range 1..8.</summary>
    public int OutlineThickness { get; set; } = 1;
    public string OutlineColor { get; set; } = "#000000";

    /// <summary>Soft halo around the layer, radius in pixels 0..16; 0 = off. Left out of JSON when off.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int Glow { get; set; }
    /// <summary>Glow color "#RRGGBB"; null = the layer Color.</summary>
    public string? GlowColor { get; set; }

    /// <summary>Image only: file name inside %AppData%\LightCrosshair\v2\images\.</summary>
    public string? ImageFile { get; set; }
    /// <summary>Image only. Range 0.1..4.</summary>
    public double ImageScale { get; set; } = 1.0;
}

public sealed class CrosshairDesign
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "";
    public bool Favorite { get; set; }
    public bool AntiAlias { get; set; } = true;
    /// <summary>Size multiplier (0.25..4) applied to every layer when drawn; the layers themselves stay as designed.</summary>
    public double Scale { get; set; } = 1.0;
    /// <summary>Opacity multiplier (0.1..1) applied on top of each layer's Opacity when drawn.</summary>
    public double Opacity { get; set; } = 1.0;
    /// <summary>Set when the design was created from a built-in preset.</summary>
    public string? SourcePresetId { get; set; }
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    /// <summary>Drawn in order: index 0 is the bottom layer. Max ContractInfo.MaxLayers.</summary>
    public List<CrosshairLayer> Layers { get; set; } = [];
}

public enum BindingMode
{
    Toggle,
    HoldToHide,
    HoldToShow,
}

[Flags]
public enum KeyModifiers
{
    None = 0,
    Alt = 1,
    Control = 2,
    Shift = 4,
    Win = 8,
}

/// <summary>
/// Key: a System.Windows.Forms.Keys name ("X", "F5", "D1", "OemTilde") or one of
/// "MiddleClick", "RightClick", "Mouse4", "Mouse5", "WheelUp", "WheelDown".
/// Wheel keys support Toggle only. Empty Key = unbound.
/// </summary>
public sealed class InputBinding
{
    public string Key { get; set; } = "";
    public KeyModifiers Modifiers { get; set; }
    public BindingMode Mode { get; set; } = BindingMode.Toggle;
}

public sealed class HotkeySettings
{
    public InputBinding ToggleVisibility { get; set; } = new() { Key = "X", Modifiers = KeyModifiers.Alt };
    /// <summary>Cycles favorites, or all crosshairs when there are no favorites.</summary>
    public InputBinding NextCrosshair { get; set; } = new() { Key = "C", Modifiers = KeyModifiers.Alt };
    public InputBinding PreviousCrosshair { get; set; } = new() { Key = "V", Modifiers = KeyModifiers.Alt };
    /// <summary>Opens the UI, or closes it when already open.</summary>
    public InputBinding OpenSettings { get; set; } = new() { Key = "L", Modifiers = KeyModifiers.Alt };
    /// <summary>Optional "hide while aiming", e.g. RightClick + HoldToHide. Toggle = press to hide, press again to show (games with toggle aim). Never the wheel. Empty Key = off (default).</summary>
    public InputBinding HoldVisibility { get; set; } = new() { Key = "", Mode = BindingMode.HoldToHide };
    /// <summary>Toggles AppSettings.FpsOverlay.Enabled (the same setting as the UI's "Show FPS overlay" switch). Toggle only.</summary>
    public InputBinding ToggleFpsOverlay { get; set; } = new() { Key = "F", Modifiers = KeyModifiers.Alt };
    /// <summary>AppSettings.Zoom while held (HoldToHide = hold), or on/off per press (Toggle). Never the wheel. Empty Key = off (default).</summary>
    public InputBinding Zoom { get; set; } = new() { Key = "", Mode = BindingMode.HoldToHide };
    /// <summary>AppSettings.DarkBoost, same modes and rules as Zoom. Empty Key = off (default).</summary>
    public InputBinding DarkBoost { get; set; } = new() { Key = "", Mode = BindingMode.HoldToHide };
    /// <summary>Starts and ends the on-screen adjust mode (arrows move, PageUp/PageDown size, Insert/Delete opacity,
    /// Home re-centers; Escape or 30 s without a key ends it). Toggle only. Empty Key = off (default).</summary>
    public InputBinding AdjustCrosshair { get; set; } = new() { Key = "" };
}

public sealed class ZoomSettings
{
    /// <summary>Range 1.5..4.</summary>
    public double Level { get; set; } = 2;
    /// <summary>Smooth instead of blocky pixels, where Windows supports it.</summary>
    public bool Smooth { get; set; }
}

/// <summary>Sides = three dots on the left and right edges; Corners = one dot in each corner.</summary>
public enum MotionDotsLayout { Sides, Corners }

/// <summary>Fixed points near the screen edges against motion sickness. Off by default.</summary>
public sealed class MotionDotsSettings
{
    public bool Enabled { get; set; }
    public MotionDotsLayout Layout { get; set; }
    /// <summary>Diameter in physical pixels, 4..32.</summary>
    public int Size { get; set; } = 12;
    /// <summary>Percent, 10..100.</summary>
    public int Opacity { get; set; } = 60;
}

public enum DarkBoostTint
{
    /// <summary>Keep the colors on screen.</summary>
    Neutral,
    Green,
    Amber,
    Cyan,
}

public sealed class DarkBoostSettings
{
    /// <summary>How much dark areas are lifted. Range 10..100.</summary>
    public int Strength { get; set; } = 50;
    public DarkBoostTint Tint { get; set; }
}

public sealed class FpsOverlaySettings
{
    public bool Enabled { get; set; }
    /// <summary>Null = same monitor as the crosshair.</summary>
    public string? MonitorDeviceName { get; set; }
    /// <summary>Physical pixels from the monitor's top-left corner.</summary>
    public int OffsetX { get; set; } = 10;
    public int OffsetY { get; set; } = 10;
    /// <summary>Range 0.5..3.</summary>
    public double Scale { get; set; } = 1.0;
    public bool ShowFrametime { get; set; } = true;
    public bool Show1PercentLow { get; set; } = true;
    /// <summary>Small frametime graph (last ~2 s). Off by default; only this option makes the overlay redraw continuously.</summary>
    public bool ShowFrametimeGraph { get; set; }
    public string TextColor { get; set; } = "#FFFFFF";
    /// <summary>Frametime graph color "#RRGGBB"; null = same as TextColor.</summary>
    public string? GraphColor { get; set; }
    public string BackgroundColor { get; set; } = "#000000";
    public double BackgroundOpacity { get; set; } = 0.5;
}

/// <summary>Applied while the game is in the foreground, restored when it leaves.</summary>
public sealed class DisplayColorSettings
{
    /// <summary>Software gamma ramp values, 100 = neutral. Range 50..150.</summary>
    public int Gamma { get; set; } = 100;
    public int Contrast { get; set; } = 100;
    public int Brightness { get; set; } = 100;
    /// <summary>Software vibrance, 50 = neutral. Range 0..100.</summary>
    public int Vibrance { get; set; } = 50;
    /// <summary>NVIDIA Digital Vibrance 0..100; null = leave the driver value alone.</summary>
    public int? NvidiaDigitalVibrance { get; set; }
}

public sealed class GameProfile
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "";
    /// <summary>Lower-case executable file name, e.g. "cs2.exe". Unique across profiles.</summary>
    public string ProcessName { get; set; } = "";
    public bool Enabled { get; set; } = true;
    public string CrosshairId { get; set; } = "";
    /// <summary>Null = never configured. Values are kept even while DisplayColorsEnabled is false.</summary>
    public DisplayColorSettings? DisplayColors { get; set; }
    /// <summary>Apply DisplayColors for this game. False = keep the values but don't touch display colors.</summary>
    public bool DisplayColorsEnabled { get; set; } = true;
    /// <summary>NVIDIA per-app driver FPS cap, written to the driver on save. Null = no cap managed by LightCrosshair.</summary>
    public int? NvidiaFpsCap { get; set; }
    /// <summary>Null = follow the global FPS overlay setting.</summary>
    public bool? FpsOverlay { get; set; }
    /// <summary>Null = use the global ToggleVisibility binding.</summary>
    public InputBinding? VisibilityBinding { get; set; }
    /// <summary>Null = use the global HoldVisibility binding; a binding with empty Key = no hold binding in this game.</summary>
    public InputBinding? HoldVisibility { get; set; }
    /// <summary>Crosshair offset in this game, physical pixels. Null = use AppSettings.OffsetX.</summary>
    public int? OffsetX { get; set; }
    /// <summary>Null = use AppSettings.OffsetY.</summary>
    public int? OffsetY { get; set; }
    /// <summary>Center on the client area of the game's window instead of the monitor (offsets still apply).</summary>
    public bool CenterOnWindow { get; set; }
    /// <summary>The crosshair follows the mouse cursor instead of staying centered (offsets still apply).</summary>
    public bool FollowCursor { get; set; }
}

/// <summary>A shortcut that selects one crosshair, like the next/previous ones (the game does not receive it).</summary>
public sealed class CrosshairKey
{
    public string CrosshairId { get; set; } = "";
    /// <summary>Always Toggle.</summary>
    public InputBinding Binding { get; set; } = new();
}

/// <summary>Hold: shown while the key is down. Toggle: one press shows it, the next goes back. Set: stays until another key or game.</summary>
public enum AlternateMode { Hold, Toggle, Set }

/// <summary>A watched key or button that swaps the crosshair without saving anything. The game still receives it.</summary>
public sealed class AlternateRule
{
    /// <summary>Key and modifiers only; how it behaves is <see cref="Mode"/>.</summary>
    public InputBinding Binding { get; set; } = new();
    public string CrosshairId { get; set; } = "";
    public AlternateMode Mode { get; set; }
    /// <summary>Null = all apps. A game with rules of its own ignores the global ones.</summary>
    public string? GameProfileId { get; set; }
}

public sealed class AppSettings
{
    /// <summary>"auto" or one of ContractInfo.SupportedLanguages.</summary>
    public string Language { get; set; } = "auto";
    public string DefaultCrosshairId { get; set; } = "";
    public bool CrosshairVisible { get; set; } = true;
    /// <summary>When true the crosshair is hidden unless a configured game is in the foreground.</summary>
    public bool ShowOnlyInConfiguredGames { get; set; }
    public bool HideDuringScreenRecording { get; set; }
    /// <summary>Null = primary monitor.</summary>
    public string? MonitorDeviceName { get; set; }
    /// <summary>Global position adjustment in physical pixels from the monitor center.</summary>
    public int OffsetX { get; set; }
    public int OffsetY { get; set; }
    public HotkeySettings Hotkeys { get; set; } = new();
    public FpsOverlaySettings FpsOverlay { get; set; } = new();
    /// <summary>Display colors applied everywhere a game profile doesn't set its own (v1 parity). Values kept while disabled.</summary>
    public DisplayColorSettings? DisplayColors { get; set; }
    public bool DisplayColorsEnabled { get; set; }
    /// <summary>Used only while HotkeySettings.Zoom is active; never applied on its own.</summary>
    public ZoomSettings Zoom { get; set; } = new();
    /// <summary>Used only while HotkeySettings.DarkBoost is active, on top of the display colors in effect.</summary>
    public DarkBoostSettings DarkBoost { get; set; } = new();
    public bool SuggestKnownGames { get; set; } = true;
    /// <summary>Process names the user said "no" to.</summary>
    public List<string> DismissedSuggestions { get; set; } = [];
    public bool StartWithWindows { get; set; }
    public bool CheckForUpdates { get; set; } = true;
    /// <summary>Window close button: false = keep running in the tray (the UI parks, overlays stay); true = exit the UI and Core.</summary>
    public bool CloseButtonExits { get; set; }
    public List<CrosshairKey> CrosshairKeys { get; set; } = [];
    /// <summary>At most 4 for all apps and 4 per game.</summary>
    public List<AlternateRule> AlternateRules { get; set; } = [];
    /// <summary>At most 4 watched keys that hide the crosshair until the aim key or the show/hide shortcut.</summary>
    public List<InputBinding> HideKeys { get; set; } = [];
    public MotionDotsSettings MotionDots { get; set; } = new();
}

/// <summary>Root of %AppData%\LightCrosshair\v2\store.json. Core is the only writer.</summary>
public sealed class StoreDocument
{
    public int SchemaVersion { get; set; } = ContractInfo.StoreSchemaVersion;
    public AppSettings Settings { get; set; } = new();
    public List<CrosshairDesign> Crosshairs { get; set; } = [];
    public List<GameProfile> GameProfiles { get; set; } = [];
    /// <summary>Newest release already announced by a notification. Written by Core only.</summary>
    public string? LastNotifiedVersion { get; set; }
    /// <summary>Games already warned about exclusive fullscreen. Written by Core only.</summary>
    public List<string> ExclusiveFullscreenNotified { get; set; } = [];
}

public sealed class HotkeyError
{
    /// <summary>"ToggleVisibility", "NextCrosshair", "PreviousCrosshair", "OpenSettings", "HoldVisibility", "ToggleFpsOverlay", "Zoom", "DarkBoost", "AdjustCrosshair", "GameProfile:{id}", "GameHold:{id}", "CrosshairKey:{crosshairId}", "AlternateRule:{index in AlternateRules}" or "HideKey:{index in HideKeys}".</summary>
    public string Action { get; set; } = "";
    public InputBinding Binding { get; set; } = new();
    public string Message { get; set; } = "";
}

public sealed class GameSuggestion
{
    public string ProcessName { get; set; } = "";
    public string DisplayName { get; set; } = "";
}

public sealed class GpuCapabilities
{
    public bool SoftwareGamma { get; set; }
    public bool NvidiaDigitalVibrance { get; set; }
    public bool NvidiaFpsCap { get; set; }
    public bool AmdColor { get; set; }
    /// <summary>Why NVIDIA digital vibrance is off: one of <see cref="GpuCapabilityReasons"/>, null when supported.</summary>
    public string? NvidiaDigitalVibranceReason { get; set; }
    /// <summary>Why the NVIDIA FPS cap is off: one of <see cref="GpuCapabilityReasons"/>, null when supported.</summary>
    public string? NvidiaFpsCapReason { get; set; }
}

public static class GpuCapabilityReasons
{
    /// <summary>The driver probe has not finished yet.</summary>
    public const string Checking = "checking";
    /// <summary>No NVIDIA GPU was detected.</summary>
    public const string NotNvidia = "not_nvidia";
    /// <summary>The NVIDIA driver API (NVAPI) could not be loaded or initialized.</summary>
    public const string DriverApi = "driver_api";
    /// <summary>NVAPI loaded, but the driver rejected this feature's probe.</summary>
    public const string ProbeFailed = "probe_failed";
}

public sealed class MonitorInfo
{
    public string DeviceName { get; set; } = "";
    public string FriendlyName { get; set; } = "";
    public bool IsPrimary { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
    public int DpiScalePercent { get; set; } = 100;
}

/// <summary>Live state owned by Core, never persisted.</summary>
public enum UpdateState { Idle, Checking, UpToDate, LocalNewer, CheckFailed, Available, Downloading, Installing, InstallFailed }

/// <summary>How this copy of the app can be updated.</summary>
public enum UpdateAction { OpenPage, Install, Command }

public sealed class UpdateInfo
{
    public UpdateState State { get; set; }
    public UpdateAction Action { get; set; }
    /// <summary>Latest release version, when known.</summary>
    public string? Version { get; set; }
}

public sealed class RuntimeState
{
    public UpdateInfo Update { get; set; } = new();
    public string CoreVersion { get; set; } = "";
    public string? ForegroundProcess { get; set; }
    public string? ActiveGameProfileId { get; set; }
    /// <summary>The crosshair currently drawn (game profile's, cycled, or default).</summary>
    public string ActiveCrosshairId { get; set; } = "";
    /// <summary>Effective visibility after settings, game rules, hold bindings and recording detection.</summary>
    public bool CrosshairShown { get; set; }
    public bool PreviewActive { get; set; }
    public List<HotkeyError> HotkeyErrors { get; set; } = [];
    public GameSuggestion? PendingSuggestion { get; set; }
    /// <summary>Last display-color failure for the current context: "apply_failed", "restore_failed" or "unsupported"; null when fine.</summary>
    public string? DisplayColorsError { get; set; }
    /// <summary>True when Windows refused the last zoom (HDR, or another magnifier in use).</summary>
    public bool ZoomFailed { get; set; }
    public GpuCapabilities Gpu { get; set; } = new();
    public List<MonitorInfo> Monitors { get; set; } = [];
}

public sealed class Snapshot
{
    public StoreDocument Store { get; set; } = new();
    public RuntimeState Runtime { get; set; } = new();
}

public sealed class PresetEntry
{
    public CrosshairDesign Design { get; set; } = new();
    /// <summary>Lower-case tags: shape ("dot", "cross", "t", "x", "circle", "box") and style ("minimal", "outlined", "high-visibility").</summary>
    public List<string> Tags { get; set; } = [];
}

public sealed class ProcessEntry
{
    public string ProcessName { get; set; } = "";
    public string? WindowTitle { get; set; }
    public string? ExePath { get; set; }
}

public sealed class ExportedImage
{
    public string FileName { get; set; } = "";
    public string PngBase64 { get; set; } = "";
}

/// <summary>File written by ExportCrosshairs (*.lcx.json).</summary>
public sealed class CrosshairExportFile
{
    public string Format { get; set; } = "lightcrosshair.crosshairs";
    public int Version { get; set; } = 1;
    public List<CrosshairDesign> Crosshairs { get; set; } = [];
    public List<ExportedImage> Images { get; set; } = [];
}
