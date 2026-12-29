using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using LightCrosshair.Contracts;
using LightCrosshair.Core;
using Xunit;

namespace LightCrosshair.Tests;

public class AdjustTests
{
    private static AdjustSession Session(StoreDocument store, string? game) => new(store.Settings.DefaultCrosshairId, game, 0, 0, 1, 1);

    [Fact]
    public void KeysMoveResizeAndFadeWithinLimits()
    {
        var session = Session(LegacyMigration.Defaults(), null);
        session.Press(Keys.Left, false); session.Press(Keys.Down, true);
        Assert.Equal((-1, 10), (session.OffsetX, session.OffsetY));
        session.Press(Keys.Home, false);
        Assert.Equal((0, 0), (session.OffsetX, session.OffsetY));
        session.Press(Keys.PageUp, false); session.Press(Keys.Delete, false);
        Assert.Equal((1.05, .95), (session.Scale, session.Opacity));
        for (int i = 0; i < 100; i++) { session.Press(Keys.PageDown, false); session.Press(Keys.Delete, false); }
        Assert.Equal((.25, .1), (session.Scale, session.Opacity));
        for (int i = 0; i < 100; i++) { session.Press(Keys.PageUp, false); session.Press(Keys.Insert, false); }
        Assert.Equal((4d, 1d), (session.Scale, session.Opacity));
    }

    [Fact]
    public void PositionGoesToTheActiveProfileElseToTheGlobalSettings()
    {
        var store = LegacyMigration.Defaults();
        store.GameProfiles.Add(new() { Id = "game", ProcessName = "game.exe", CrosshairId = store.Settings.DefaultCrosshairId });
        var inGame = Session(store, "game"); inGame.Press(Keys.Right, true); inGame.Commit(store);
        Assert.Equal((10, 0), (store.GameProfiles[0].OffsetX, store.GameProfiles[0].OffsetY));
        Assert.Equal((0, 0), (store.Settings.OffsetX, store.Settings.OffsetY));
        var global = Session(store, null); global.Press(Keys.Up, false); global.Commit(store);
        Assert.Equal(-1, store.Settings.OffsetY);
    }

    [Fact]
    public void UntouchedValuesAreNotWritten()
    {
        var store = LegacyMigration.Defaults();
        store.GameProfiles.Add(new() { Id = "game", ProcessName = "game.exe", CrosshairId = store.Settings.DefaultCrosshairId });
        var session = Session(store, "game");
        Assert.False(session.Changed);
        session.Press(Keys.PageUp, false); session.Commit(store);
        Assert.Null(store.GameProfiles[0].OffsetX);
        var design = store.Crosshairs.First(d => d.Id == store.Settings.DefaultCrosshairId);
        Assert.Equal((1.05, 1d), (design.Scale, design.Opacity));
    }

    [Fact]
    public void ScaleAndOpacityApplyAtRenderTimeAndKeepTheLayers()
    {
        var design = new CrosshairDesign { AntiAlias = false, Layers = [new() { Kind = LayerKind.Dot, Length = 10, Color = "#FF0000", Outline = false }] };
        var renderer = new LayerRenderer(Path.GetTempPath());
        var normal = renderer.Bounds(design);
        design.Scale = 2;
        var doubled = renderer.Bounds(design);
        Assert.True(doubled.Width > normal.Width);
        design.Opacity = .5;
        using var bitmap = renderer.Render(design, 32, null);
        Assert.InRange(bitmap.GetPixel(16, 16).A, 120, 135);
        Assert.Equal(10, design.Layers[0].Length);
    }

    [Fact]
    public void ShareCodesCarryScaleAndOpacityAndValidationClampsThem()
    {
        var design = LegacyMigration.Defaults().Crosshairs[0];
        design.Scale = 1.5; design.Opacity = .6;
        var decoded = ShareCode.Decode(ShareCode.Encode(design, Path.GetTempPath()), Path.GetTempPath());
        Assert.Equal((1.5, .6), (decoded.Scale, decoded.Opacity));
        design.Scale = 9; design.Opacity = 0;
        var clamped = Validation.Design(design, Path.GetTempPath());
        Assert.Equal((4d, .1), (clamped.Scale, clamped.Opacity));
    }

    [Fact]
    public void AdjustModeIsUnboundByDefaultAndToggleOnly()
    {
        var store = LegacyMigration.Defaults();
        Assert.DoesNotContain(InputBindings.Resolve(store.Settings, GameRules.Evaluate(store, null)), a => a.Action == "AdjustCrosshair");
        store.Settings.Hotkeys.AdjustCrosshair = new() { Key = "F8", Mode = Contracts.BindingMode.HoldToHide };
        Assert.Throws<CoreException>(() => Validation.Settings(store.Settings, store.Crosshairs));
        store.Settings.Hotkeys.AdjustCrosshair.Mode = Contracts.BindingMode.Toggle;
        var settings = Validation.Settings(store.Settings, store.Crosshairs);
        Assert.Contains(InputBindings.Resolve(settings, GameRules.Evaluate(store, null)), a => a.HotkeyId == 9008);
    }
}
