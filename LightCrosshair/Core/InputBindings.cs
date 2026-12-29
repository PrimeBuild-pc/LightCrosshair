using LightCrosshair.Contracts;

namespace LightCrosshair.Core;

/// <param name="Watched">Only observed: the game still receives the key, so it is never registered as a hotkey.</param>
internal sealed record BoundAction(string Action, InputBinding Input, VisibilityBinding Binding, int HotkeyId, bool Watched = false)
{
    internal string? CrosshairId { get; init; }
    internal AlternateMode Alternate { get; init; }
    /// <summary>Registered with RegisterHotKey, which keeps the key from the game. Everything else goes through the input observer.</summary>
    internal bool Consumed => !Watched && Binding is { Input: BindingInput.Keyboard, Mode: BindingMode.Toggle };
}

internal static class InputBindings
{
    internal const int AimId = 9004, ZoomId = 9006, DarkBoostId = 9007;
    // Ids for the lists; 9100-9113 belong to the adjust mode.
    internal const int CrosshairKeyFirstId = 9200, AlternateFirstId = 9400, HideFirstId = 9800;
    internal static VisibilityBinding Convert(InputBinding input)
    {
        bool mouse = Enum.TryParse<BindingInput>(input.Key, out var trigger) && trigger != BindingInput.Keyboard;
        return new() { Input = mouse ? trigger : BindingInput.Keyboard, Key = mouse ? 0 : (int)Enum.Parse<Keys>(input.Key), Modifiers = (int)input.Modifiers, Mode = (BindingMode)input.Mode };
    }
    internal static List<BoundAction> Resolve(AppSettings settings, GameContext context)
    {
        var actions = new List<BoundAction>();
        Add(context.Game?.VisibilityBinding is null ? "ToggleVisibility" : "GameProfile:" + context.Game.Id, context.Binding, 9000);
        Add("NextCrosshair", settings.Hotkeys.NextCrosshair, 9001);
        Add("PreviousCrosshair", settings.Hotkeys.PreviousCrosshair, 9002);
        Add("OpenSettings", settings.Hotkeys.OpenSettings, 9003);
        Add(context.Game?.HoldVisibility is null ? "HoldVisibility" : "GameHold:" + context.Game.Id,
            context.Game?.HoldVisibility ?? settings.Hotkeys.HoldVisibility, 9004);
        Add("ToggleFpsOverlay", settings.Hotkeys.ToggleFpsOverlay, 9005);
        Add("Zoom", settings.Hotkeys.Zoom, 9006);
        Add("DarkBoost", settings.Hotkeys.DarkBoost, 9007);
        Add("AdjustCrosshair", settings.Hotkeys.AdjustCrosshair, 9008);
        for (int i = 0; i < settings.CrosshairKeys.Count; i++)
        {
            var key = settings.CrosshairKeys[i];
            if (!string.IsNullOrEmpty(key.Binding.Key))
                actions.Add(new("CrosshairKey:" + key.CrosshairId, key.Binding, Convert(key.Binding), CrosshairKeyFirstId + i) { CrosshairId = key.CrosshairId });
        }
        // A game with rules of its own replaces the global ones, like its visibility shortcuts do.
        var rules = settings.AlternateRules.Select((rule, index) => (rule, index)).ToList();
        string? scope = context.Game is { } game && rules.Any(r => r.rule.GameProfileId == game.Id) ? game.Id : null;
        foreach (var (rule, index) in rules.Where(r => r.rule.GameProfileId == scope))
        {
            if (string.IsNullOrEmpty(rule.Binding.Key)) continue;
            var input = new InputBinding { Key = rule.Binding.Key, Modifiers = rule.Binding.Modifiers,
                Mode = rule.Mode == AlternateMode.Hold ? Contracts.BindingMode.HoldToShow : Contracts.BindingMode.Toggle };
            actions.Add(new("AlternateRule:" + index, input, Convert(input), AlternateFirstId + index, true) { CrosshairId = rule.CrosshairId, Alternate = rule.Mode });
        }
        for (int i = 0; i < settings.HideKeys.Count; i++)
        {
            var input = settings.HideKeys[i];
            if (!string.IsNullOrEmpty(input.Key)) actions.Add(new("HideKey:" + i, input, Convert(input), HideFirstId + i, true));
        }
        return actions;
        void Add(string action, InputBinding input, int id)
        { if (!string.IsNullOrEmpty(input.Key)) actions.Add(new(action, input, Convert(input), id)); }
    }
    internal static HashSet<int> Conflicts(List<BoundAction> actions) => actions
        .GroupBy(a => (a.Binding.Input, a.Binding.Key, a.Binding.Modifiers))
        .SelectMany(g => g.Where(a => g.Any(b => b.HotkeyId != a.HotkeyId && !Shareable(a, b))).Select(a => a.HotkeyId)).ToHashSet();
    // One key can aim (or zoom) and swap the crosshair at once: that is how "another crosshair while aiming" works.
    private static bool Shareable(BoundAction a, BoundAction b) =>
        a.CrosshairId is not null && a.Watched && b.HotkeyId is AimId or ZoomId or DarkBoostId ||
        b.CrosshairId is not null && b.Watched && a.HotkeyId is AimId or ZoomId or DarkBoostId;
}
