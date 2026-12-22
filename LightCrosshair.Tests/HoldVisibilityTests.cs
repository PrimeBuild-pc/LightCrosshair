using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using LightCrosshair.Contracts;
using LightCrosshair.Core;
using Xunit;

namespace LightCrosshair.Tests;

public class HoldVisibilityTests
{
    [Theory]
    [InlineData(BindingMode.HoldToHide, false)]
    [InlineData(BindingMode.HoldToShow, true)]
    public void HoldIsTransientAndFocusOrCaptureCancellationRequiresARelease(BindingMode mode, bool shown)
    {
        var state = new VisibilityBindingState();
        var binding = new VisibilityBinding { Input = BindingInput.RightClick, Key = 0, Modifiers = 0, Mode = mode };
        Assert.False(state.Process(binding, BindingInput.RightClick, 0, 0, true)); Assert.Equal(shown, state.Override);
        state.CancelUntilRelease(); Assert.Null(state.Override);
        state.CancelUntilRelease();
        state.Process(binding, BindingInput.RightClick, 0, 0, true); Assert.Null(state.Override);
        state.Process(binding, BindingInput.RightClick, 0, 0, false); Assert.Null(state.Override);
        state.Process(binding, BindingInput.RightClick, 0, 0, true); Assert.Equal(shown, state.Override);
        state.Process(binding, BindingInput.RightClick, 0, 0, false); Assert.Null(state.Override);
    }
    [Theory]
    [InlineData("follow", "RightClick")]
    [InlineData("off", null)]
    [InlineData("own", "Mouse5")]
    public void GameCanInheritDisableOrOverrideTheIndependentHold(string policy, string? expected)
    {
        var store = LegacyMigration.Defaults();
        store.Settings.Hotkeys.HoldVisibility = new() { Key = "RightClick", Mode = Contracts.BindingMode.HoldToHide };
        store.GameProfiles.Add(new() { Id = "game", ProcessName = "game.exe", CrosshairId = store.Settings.DefaultCrosshairId,
            HoldVisibility = policy == "follow" ? null : new() { Key = policy == "off" ? "" : "Mouse5", Mode = Contracts.BindingMode.HoldToShow } });
        var bindings = InputBindings.Resolve(store.Settings, GameRules.Evaluate(store, "game.exe"));
        Assert.Equal(expected, bindings.FirstOrDefault(b => b.HotkeyId == 9004)?.Input.Key);
        Assert.Equal("X", bindings.Single(b => b.HotkeyId == 9000).Input.Key);
        Assert.True(store.Settings.CrosshairVisible);
        Assert.Equal("RightClick", InputBindings.Resolve(store.Settings, GameRules.Evaluate(store, "other.exe")).Single(b => b.HotkeyId == 9004).Input.Key);
    }
    [Fact]
    public void ZoomAndDarkBoostAreUnboundByDefaultAlsoInOlderFilesAndTheirValuesAreValidated()
    {
        var store = LegacyMigration.Defaults();
        var json = System.Text.Json.Nodes.JsonNode.Parse(System.Text.Json.JsonSerializer.Serialize(store.Settings, ContractJson.Options))!;
        Assert.True(json.AsObject().Remove("zoom") && json.AsObject().Remove("darkBoost"));
        Assert.True(json["hotkeys"]!.AsObject().Remove("zoom") && json["hotkeys"]!.AsObject().Remove("darkBoost"));
        var settings = Validation.Settings(System.Text.Json.JsonSerializer.Deserialize<AppSettings>(json.ToJsonString(), ContractJson.Options)!, store.Crosshairs);
        Assert.Equal((2.0, false, 50, DarkBoostTint.Neutral), (settings.Zoom.Level, settings.Zoom.Smooth, settings.DarkBoost.Strength, settings.DarkBoost.Tint));
        Assert.DoesNotContain(InputBindings.Resolve(settings, GameRules.Evaluate(store, "game.exe")), b => b.HotkeyId is 9006 or 9007);

        settings.Zoom.Level = 9; settings.DarkBoost.Strength = 0;
        settings.Hotkeys.Zoom = new() { Key = "Mouse5", Mode = Contracts.BindingMode.HoldToShow };
        settings.Hotkeys.DarkBoost = new() { Key = "B", Modifiers = KeyModifiers.Alt, Mode = Contracts.BindingMode.Toggle };
        settings = Validation.Settings(settings, store.Crosshairs);
        Assert.Equal((4.0, 10), (settings.Zoom.Level, settings.DarkBoost.Strength));
        Assert.Equal(Contracts.BindingMode.HoldToHide, settings.Hotkeys.Zoom.Mode); Assert.Equal(Contracts.BindingMode.Toggle, settings.Hotkeys.DarkBoost.Mode);
        store.Settings = settings;
        Assert.Equal(new[] { 9006, 9007 }, InputBindings.Resolve(settings, GameRules.Evaluate(store, "game.exe")).Select(b => b.HotkeyId).Where(id => id is 9006 or 9007));

        settings.Hotkeys.Zoom = new() { Key = "WheelUp" }; Assert.Throws<CoreException>(() => Validation.Settings(settings, store.Crosshairs));
        settings.Hotkeys.Zoom = new(); settings.DarkBoost.Tint = (DarkBoostTint)9; Assert.Throws<CoreException>(() => Validation.Settings(settings, store.Crosshairs));
    }
    [Theory]
    [InlineData("WheelUp", Contracts.BindingMode.HoldToHide)]
    [InlineData("WheelDown", Contracts.BindingMode.Toggle)]
    public void HoldRejectsWheel(string key, Contracts.BindingMode mode)
        => Assert.Throws<CoreException>(() => Validation.HoldBinding(new() { Key = key, Mode = mode }));
    [Fact]
    public void AimToggleHidesOnOnePressRestoresOnTheNextAndToleratesSprintModifiers()
    {
        Assert.Equal(Contracts.BindingMode.Toggle, Validation.HoldBinding(new() { Key = "RightClick", Mode = Contracts.BindingMode.Toggle }).Mode);
        var state = new VisibilityBindingState();
        var binding = new VisibilityBinding { Input = BindingInput.RightClick, Key = 0, Modifiers = 0, Mode = BindingMode.Toggle };
        // Shift held (sprint) still counts for the aim toggle; Form1 flips on a true result.
        Assert.True(state.Process(binding, BindingInput.RightClick, 0, 4, true, anyModifiers: true)); state.Flip();
        Assert.False(state.Process(binding, BindingInput.RightClick, 0, 4, false)); Assert.Equal(false, state.Override);
        Assert.True(state.Process(binding, BindingInput.RightClick, 0, 0, true, anyModifiers: true)); state.Flip();
        state.Process(binding, BindingInput.RightClick, 0, 0, false); Assert.Null(state.Override);
        Assert.False(state.Process(binding, BindingInput.RightClick, 0, 4, true)); // other toggles keep the exact chord
        state.Process(binding, BindingInput.RightClick, 0, 4, false);
        state.Flip(); state.CancelUntilRelease(); Assert.Null(state.Override); // focus change restores the crosshair
    }
    [Fact]
    public async Task LegacyHoldMovesToItsOwnBindingAndKeepsAltXToggle()
    {
        string root = Path.Combine(Path.GetTempPath(), "lc-final-hold-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            const string source = "{\"VisibilityBinding\":{\"Input\":\"RightClick\",\"Key\":0,\"Modifiers\":0,\"Mode\":\"HoldToHide\"}}";
            await File.WriteAllTextAsync(Path.Combine(root, "crosshair_settings.json"), source);
            var doc = await LegacyMigration.LoadAsync(root, Path.Combine(root, "v2", "images"));
            Assert.Equal("RightClick", doc.Settings.Hotkeys.HoldVisibility.Key);
            Assert.Equal(Contracts.BindingMode.HoldToHide, doc.Settings.Hotkeys.HoldVisibility.Mode);
            Assert.Equal("X", doc.Settings.Hotkeys.ToggleVisibility.Key);
            Assert.Equal(KeyModifiers.Alt, doc.Settings.Hotkeys.ToggleVisibility.Modifiers);
            Assert.Equal(source, await File.ReadAllTextAsync(Path.Combine(root, "crosshair_settings.json")));
        }
        finally { Directory.Delete(root, true); }
    }
}
