using System.Linq;
using LightCrosshair.Contracts;
using LightCrosshair.Core;
using Xunit;

namespace LightCrosshair.Tests;

public class SwitchingTests
{
    private static StoreDocument Store(out string first, out string second)
    {
        var store = LegacyMigration.Defaults();
        first = store.Settings.DefaultCrosshairId;
        var other = Validation.Copy(store.Crosshairs[0]);
        other.Id = second = "other";
        store.Crosshairs.Add(other);
        return store;
    }

    private static System.Collections.Generic.List<BoundAction> Resolve(StoreDocument store, string? process = null) =>
        InputBindings.Resolve(store.Settings, GameRules.Evaluate(store, process));

    [Fact]
    public void NewShortcutsAreEmptyByDefaultAndOnlyCrosshairKeysAreKeptFromTheGame()
    {
        var store = Store(out var first, out _);
        Assert.DoesNotContain(Resolve(store), a => a.HotkeyId >= InputBindings.CrosshairKeyFirstId);
        store.Settings.CrosshairKeys.Add(new() { CrosshairId = first, Binding = new() { Key = "F1" } });
        store.Settings.AlternateRules.Add(new() { CrosshairId = first, Binding = new() { Key = "D1" }, Mode = AlternateMode.Set });
        store.Settings.AlternateRules.Add(new() { CrosshairId = first, Binding = new() { Key = "Q" }, Mode = AlternateMode.Hold });
        store.Settings.HideKeys.Add(new() { Key = "Tab" });
        var actions = Resolve(store).Where(a => a.HotkeyId >= InputBindings.CrosshairKeyFirstId).ToList();
        Assert.Equal(["CrosshairKey:" + first, "AlternateRule:0", "AlternateRule:1", "HideKey:0"], actions.Select(a => a.Action));
        Assert.Equal([true, false, false, false], actions.Select(a => a.Consumed));
        Assert.Equal(Contracts.BindingMode.HoldToShow, (Contracts.BindingMode)actions[2].Binding.Mode);
        Assert.Equal(actions.Count, actions.Select(a => a.HotkeyId).Distinct().Count());
    }

    [Fact]
    public void AGameWithItsOwnRulesIgnoresTheGlobalOnes()
    {
        var store = Store(out var first, out var second);
        store.GameProfiles.Add(new() { Id = "game", ProcessName = "game.exe", CrosshairId = first });
        store.Settings.AlternateRules.Add(new() { CrosshairId = first, Binding = new() { Key = "D1" } });
        store.Settings.AlternateRules.Add(new() { CrosshairId = second, Binding = new() { Key = "D2" }, GameProfileId = "game" });
        Assert.Equal(["AlternateRule:1"], Resolve(store, "game.exe").Where(a => a.CrosshairId is not null).Select(a => a.Action));
        Assert.Equal(["AlternateRule:0"], Resolve(store, "other.exe").Where(a => a.CrosshairId is not null).Select(a => a.Action));
    }

    [Fact]
    public void ARuleMayShareTheAimKeyButNothingElse()
    {
        var store = Store(out var first, out var second);
        store.Settings.Hotkeys.HoldVisibility = new() { Key = "RightClick", Mode = Contracts.BindingMode.HoldToShow };
        store.Settings.AlternateRules.Add(new() { CrosshairId = second, Binding = new() { Key = "RightClick" }, Mode = AlternateMode.Hold });
        Assert.Empty(InputBindings.Conflicts(Resolve(store)));

        // A second rule on the same key, a hide key or a shortcut the game would not receive are conflicts.
        store.Settings.AlternateRules.Add(new() { CrosshairId = first, Binding = new() { Key = "RightClick" } });
        Assert.Contains(InputBindings.AlternateFirstId, InputBindings.Conflicts(Resolve(store)));
        store.Settings.AlternateRules.Clear();
        store.Settings.HideKeys.Add(new() { Key = "RightClick" });
        Assert.Equal(2, InputBindings.Conflicts(Resolve(store)).Count);
        store.Settings.HideKeys.Clear();
        store.Settings.CrosshairKeys.Add(new() { CrosshairId = first, Binding = Validation.Copy(store.Settings.Hotkeys.ToggleVisibility) });
        Assert.Equal([9000, InputBindings.CrosshairKeyFirstId], InputBindings.Conflicts(Resolve(store)).Order());
    }

    [Fact]
    public void HeldWinsOverPressedWhichWinsOverSet()
    {
        var switching = new CrosshairSwitching();
        Assert.Null(switching.Crosshair);
        switching.Press(AlternateMode.Set, "rifle"); Assert.Equal("rifle", switching.Crosshair);
        switching.Press(AlternateMode.Toggle, "lean"); Assert.Equal("lean", switching.Crosshair);
        switching.Hold(1, "aim", true); switching.Hold(2, "scope", true); Assert.Equal("scope", switching.Crosshair);
        switching.Hold(2, "scope", false); Assert.Equal("aim", switching.Crosshair);
        switching.ReleaseHolds(); Assert.Equal("lean", switching.Crosshair);
        switching.Press(AlternateMode.Toggle, "lean"); Assert.Equal("rifle", switching.Crosshair);
        // A weapon key also ends what a lean key had toggled.
        switching.Press(AlternateMode.Toggle, "lean"); switching.Press(AlternateMode.Set, "pistol"); Assert.Equal("pistol", switching.Crosshair);
        switching.Hide(); Assert.True(switching.Hidden);
        Assert.True(switching.Restore()); Assert.False(switching.Restore());
        switching.Hide(); switching.Clear();
        Assert.Equal((null, false), (switching.Crosshair, switching.Hidden));
    }

    [Fact]
    public void StoredShortcutsWithoutAKeyOrACrosshairAreDroppedAndTheLimitsHold()
    {
        var store = Store(out var first, out var second);
        store.Settings.CrosshairKeys.AddRange([new() { CrosshairId = "gone", Binding = new() { Key = "F1" } },
            new() { CrosshairId = first }, new() { CrosshairId = second, Binding = new() { Key = "F2" } }]);
        store.Settings.AlternateRules.Add(new() { CrosshairId = "gone", Binding = new() { Key = "D1" } });
        store.Settings.HideKeys.Add(new());
        var settings = Validation.Settings(store.Settings, store.Crosshairs);
        Assert.Equal([second], settings.CrosshairKeys.Select(k => k.CrosshairId));
        Assert.Empty(settings.AlternateRules); Assert.Empty(settings.HideKeys);

        settings.AlternateRules = [new() { CrosshairId = first, Binding = new() { Key = "WheelUp" }, Mode = AlternateMode.Hold }];
        Assert.Throws<CoreException>(() => Validation.Settings(settings, store.Crosshairs));
        settings.AlternateRules = Enumerable.Range(1, 5).Select(i => new AlternateRule { CrosshairId = first, Binding = new() { Key = "D" + i } }).ToList();
        Assert.Throws<CoreException>(() => Validation.Settings(settings, store.Crosshairs));
        settings.AlternateRules = [];
        settings.HideKeys = Enumerable.Range(1, 5).Select(i => new InputBinding { Key = "F" + i }).ToList();
        Assert.Throws<CoreException>(() => Validation.Settings(settings, store.Crosshairs));
    }

    [Fact]
    public void TheTrayListsFavoritesPlusTheOneInUseAndSelectingWritesTheRightProfile()
    {
        var store = Store(out var first, out var second);
        Assert.Equal(2, CrosshairCycling.MenuChoices(store, first).Count);
        store.Crosshairs.Single(d => d.Id == second).Favorite = true;
        Assert.Equal([first, second], CrosshairCycling.MenuChoices(store, first).Select(d => d.Id));
        Assert.Equal([second], CrosshairCycling.MenuChoices(store, second).Select(d => d.Id));

        store.GameProfiles.Add(new() { Id = "game", ProcessName = "game.exe", CrosshairId = first });
        Assert.Equal(second, CrosshairCycling.Select(store, "game", second));
        Assert.Equal((second, first), (store.GameProfiles[0].CrosshairId, store.Settings.DefaultCrosshairId));
        CrosshairCycling.Select(store, null, second);
        Assert.Equal(second, store.Settings.DefaultCrosshairId);
        Assert.Null(CrosshairCycling.Select(store, null, "gone"));
    }
}
