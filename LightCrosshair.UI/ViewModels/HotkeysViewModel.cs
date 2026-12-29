using System.Runtime.InteropServices;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LightCrosshair.UI.Core;
using LightCrosshair.UI.Localization;
using LightCrosshair.UI.Services;

namespace LightCrosshair.UI.ViewModels;

public sealed partial class HotkeyRow : ObservableObject
{
    public required string Action { get; init; }
    public required string LabelKey { get; init; }
    public bool AllowsHold { get; init; }
    public bool HoldOnly { get; init; }
    /// <summary>Zoom and Dark Boost: held or pressed on/off, instead of hiding the crosshair.</summary>
    public bool IsEffect { get; init; }
    public bool IsAim => HoldOnly && !IsEffect;
    public bool IsAdjust => Action == "AdjustCrosshair";
    public bool AllowWheel => !HoldOnly;
    [ObservableProperty] private InputBinding _binding = new();
    [ObservableProperty] private string _display = "";
    [ObservableProperty] private string _warning = "";
    [ObservableProperty] private string _failure = "";
    [ObservableProperty] private bool _capturing;

    public void RefreshText() => Display = HotkeyRules.Format(Binding);

    public override string ToString() => Loc.Instance[LabelKey];
}

public sealed partial class HotkeysViewModel : ObservableObject
{
    private readonly ICoreClient _core;
    private readonly IUiServices _ui;
    private HotkeySettings _hotkeys = new();

    [RelayCommand]
    private async Task SetCaptureAsync(bool active)
    {
        try { await _core.SetInputCaptureAsync(active).ConfigureAwait(true); }
        catch (CoreException) { }
        catch (Exception) { }
    }

    public HotkeysViewModel(ICoreClient core, IUiServices ui)
    {
        _core = core;
        _ui = ui;
        Rows =
        [
            new HotkeyRow { Action = "ToggleVisibility", LabelKey = "Hotkeys_ToggleVisibility" },
            new HotkeyRow { Action = "HoldVisibility", LabelKey = "Hotkeys_WhileHeld", AllowsHold = true, HoldOnly = true },
            new HotkeyRow { Action = "NextCrosshair", LabelKey = "Hotkeys_Next" },
            new HotkeyRow { Action = "PreviousCrosshair", LabelKey = "Hotkeys_Previous" },
            new HotkeyRow { Action = "OpenSettings", LabelKey = "Hotkeys_OpenSettings" },
            new HotkeyRow { Action = "ToggleFpsOverlay", LabelKey = "Hotkeys_ToggleFps" },
            new HotkeyRow { Action = "Zoom", LabelKey = "Hotkeys_Zoom", AllowsHold = true, HoldOnly = true, IsEffect = true },
            new HotkeyRow { Action = "DarkBoost", LabelKey = "Hotkeys_DarkBoost", AllowsHold = true, HoldOnly = true, IsEffect = true },
            new HotkeyRow { Action = "AdjustCrosshair", LabelKey = "Hotkeys_Adjust" },
        ];
        Loc.Instance.Changed += (_, _) =>
        {
            foreach (var row in Rows) row.RefreshText();
            if (_core.Snapshot is { } snapshot) RefreshChoices(snapshot.Store);
        };
    }

    public IReadOnlyList<HotkeyRow> Rows { get; }

    [ObservableProperty] private string _error = "";

    public void Apply(Snapshot snapshot)
    {
        _hotkeys = JsonClone.Clone(snapshot.Store.Settings.Hotkeys);
        Set("ToggleVisibility", _hotkeys.ToggleVisibility);
        Set("NextCrosshair", _hotkeys.NextCrosshair);
        Set("PreviousCrosshair", _hotkeys.PreviousCrosshair);
        Set("OpenSettings", _hotkeys.OpenSettings);
        Set("HoldVisibility", _hotkeys.HoldVisibility);
        Set("ToggleFpsOverlay", _hotkeys.ToggleFpsOverlay);
        Set("Zoom", _hotkeys.Zoom);
        Set("DarkBoost", _hotkeys.DarkBoost);
        Set("AdjustCrosshair", _hotkeys.AdjustCrosshair);
        ApplyLists(snapshot);
        ApplyErrors(snapshot);
    }

    public void ApplyRuntime(RuntimeState runtime) => ApplyErrors(new Snapshot { Runtime = runtime, Store = _core.Snapshot?.Store ?? new StoreDocument() });

    [RelayCommand]
    private async Task CommitAsync(HotkeyCommit? commit)
    {
        if (commit == null) return;
        var row = Rows.First(item => item.Action == commit.Action);
        if (row.HoldOnly && HotkeyRules.IsWheel(commit.Binding.Key)) { row.Warning = Loc.Instance[row.IsEffect ? "Hotkeys_NoWheel" : "Hotkeys_HoldButtonsOnly"]; return; }
        var binding = HotkeyRules.Copy(commit.Binding);
        if (!row.AllowsHold) binding.Mode = BindingMode.Toggle;
        if (HotkeyRules.IsWheel(binding.Key) && binding.Mode != BindingMode.Toggle)
        {
            row.Warning = Loc.Instance["Hotkeys_WheelOnly"];
            return;
        }
        var others = GameBindings().Concat(ListBindings(null));
        var conflict = HotkeyRules.ConflictWith(row.Action, binding, With(row.Action, binding), others);
        if (conflict != null)
        {
            row.Warning = Loc.Instance.Format("Hotkeys_Conflict", Label(conflict));
            row.RefreshText();
            return;
        }
        if (binding.Mode == BindingMode.Toggle && !HotkeyRules.IsMouse(binding.Key) && !string.IsNullOrEmpty(binding.Key) && KeyCodes.TryVirtualKey(binding.Key, out var virtualKey))
        {
            if (!HotkeyProbe.IsFree(_ui.WindowHandle, (int)binding.Modifiers, virtualKey))
            {
                row.Warning = Loc.Instance["Hotkeys_Reserved"];
                return;
            }
        }
        row.Warning = "";
        Assign(row.Action, binding);
        row.Binding = HotkeyRules.Copy(binding);
        row.RefreshText();
        await SaveAsync().ConfigureAwait(true);
    }

    [RelayCommand]
    private async Task ClearAsync(string? action)
    {
        if (action == null) return;
        var row = Rows.First(item => item.Action == action);
        row.Binding = new InputBinding { Mode = row.HoldOnly ? BindingMode.HoldToHide : BindingMode.Toggle };
        Assign(action, row.Binding);
        row.Warning = "";
        row.RefreshText();
        await SaveAsync().ConfigureAwait(true);
    }



    [RelayCommand]
    private async Task SetModeAsync(ModeChange? change)
    {
        if (change == null) return;
        var row = Rows.First(item => item.Action == change.Action);
        if (!row.AllowsHold && change.Mode != BindingMode.Toggle) return;
        if (HotkeyRules.IsWheel(row.Binding.Key) && change.Mode != BindingMode.Toggle)
        {
            row.Warning = Loc.Instance["Hotkeys_WheelOnly"];
            row.Binding = HotkeyRules.Copy(row.Binding);
            return;
        }
        var binding = HotkeyRules.Copy(row.Binding);
        binding.Mode = change.Mode;
        row.Binding = binding;
        row.Warning = "";
        Assign(row.Action, binding);
        row.RefreshText();
        await SaveAsync().ConfigureAwait(true);
    }

    private async Task SaveAsync()
    {
        var snapshot = _core.Snapshot;
        if (snapshot == null) return;
        var settings = JsonClone.Clone(snapshot.Store.Settings);
        settings.Hotkeys = JsonClone.Clone(_hotkeys);
        WriteLists(settings);
        try { await _core.SaveSettingsAsync(settings).ConfigureAwait(true); }
        catch (CoreException ex) { Error = ErrorText.For(ex.Code); }
        catch (Exception) { Error = ErrorText.For(null); }
    }

    private void ApplyErrors(Snapshot snapshot)
    {
        foreach (var row in Rows)
        {
            var failure = snapshot.Runtime.HotkeyErrors.FirstOrDefault(item => item.Action == row.Action);
            row.Failure = failure == null ? "" : Loc.Instance["Hotkeys_RegisterFailed"];
        }
        foreach (var row in ListRows)
            row.Failure = snapshot.Runtime.HotkeyErrors.Any(item => item.Action == row.CoreAction) ? Loc.Instance["Hotkeys_RegisterFailed"] : "";
    }

    private void Set(string action, InputBinding binding)
    {
        var row = Rows.First(item => item.Action == action);
        row.Binding = HotkeyRules.Copy(binding);
        row.RefreshText();
    }

    private void Assign(string action, InputBinding binding)
    {
        var copy = HotkeyRules.Copy(binding);
        switch (action)
        {
            case "NextCrosshair": _hotkeys.NextCrosshair = copy; break;
            case "PreviousCrosshair": _hotkeys.PreviousCrosshair = copy; break;
            case "OpenSettings": _hotkeys.OpenSettings = copy; break;
            case "HoldVisibility": _hotkeys.HoldVisibility = copy; break;
            case "ToggleFpsOverlay": _hotkeys.ToggleFpsOverlay = copy; break;
            case "Zoom": _hotkeys.Zoom = copy; break;
            case "DarkBoost": _hotkeys.DarkBoost = copy; break;
            case "AdjustCrosshair": _hotkeys.AdjustCrosshair = copy; break;
            default: _hotkeys.ToggleVisibility = copy; break;
        }
    }

    private HotkeySettings With(string action, InputBinding candidate)
    {
        var copy = JsonClone.Clone(_hotkeys);
        switch (action)
        {
            case "NextCrosshair": copy.NextCrosshair = candidate; break;
            case "PreviousCrosshair": copy.PreviousCrosshair = candidate; break;
            case "OpenSettings": copy.OpenSettings = candidate; break;
            case "HoldVisibility": copy.HoldVisibility = candidate; break;
            case "ToggleFpsOverlay": copy.ToggleFpsOverlay = candidate; break;
            case "Zoom": copy.Zoom = candidate; break;
            case "DarkBoost": copy.DarkBoost = candidate; break;
            case "AdjustCrosshair": copy.AdjustCrosshair = candidate; break;
            default: copy.ToggleVisibility = candidate; break;
        }
        return copy;
    }

    private IEnumerable<(string Action, InputBinding Binding)> GameBindings()
    {
        var profiles = _core.Snapshot?.Store.GameProfiles ?? [];
        foreach (var profile in profiles)
        {
            if (profile.VisibilityBinding is { Key.Length: > 0 } binding)
                yield return ("GameProfile:" + profile.Id, binding);
        }
    }

    private static string Label(string action) => action switch
    {
        "ToggleVisibility" => Loc.Instance["Hotkeys_ToggleVisibility"],
        "NextCrosshair" => Loc.Instance["Hotkeys_Next"],
        "PreviousCrosshair" => Loc.Instance["Hotkeys_Previous"],
        "OpenSettings" => Loc.Instance["Hotkeys_OpenSettings"],
        "HoldVisibility" => Loc.Instance["Hotkeys_WhileHeld"],
        "ToggleFpsOverlay" => Loc.Instance["Hotkeys_ToggleFps"],
        "Zoom" => Loc.Instance["Hotkeys_Zoom"],
        "DarkBoost" => Loc.Instance["Hotkeys_DarkBoost"],
        "AdjustCrosshair" => Loc.Instance["Hotkeys_Adjust"],
        _ when action.StartsWith("GameProfile:", StringComparison.Ordinal) => Loc.Instance["Games_VisibilityOverride"],
        _ when action.StartsWith("CrosshairKey:", StringComparison.Ordinal) => Loc.Instance["Hotkeys_CrosshairKeys"],
        _ when action.StartsWith("AlternateRule:", StringComparison.Ordinal) => Loc.Instance["Hotkeys_Alternate"],
        _ when action.StartsWith("HideKey:", StringComparison.Ordinal) => Loc.Instance["Hotkeys_Hide"],
        _ => action,
    };
}

public sealed class HotkeyCommit
{
    public required string Action { get; init; }
    public required InputBinding Binding { get; init; }
    /// <summary>Set instead of Action by the rows of the shortcut lists.</summary>
    public ShortcutRow? Row { get; init; }
}

public sealed class ModeChange
{
    public required string Action { get; init; }
    public BindingMode Mode { get; init; }
}

internal static class HotkeyProbe
{
    public static bool IsFree(IntPtr hwnd, int modifiers, int virtualKey)
    {
        if (hwnd == IntPtr.Zero || virtualKey == 0) return true;
        const int id = 0x4C11;
        if (!RegisterHotKey(hwnd, id, (uint)(modifiers | 0x4000), (uint)virtualKey))
            return false;
        UnregisterHotKey(hwnd, id);
        return true;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
}
