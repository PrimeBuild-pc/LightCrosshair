using LightCrosshair.UI.Core;
using LightCrosshair.UI.Localization;
using LightCrosshair.UI.Services;
using LightCrosshair.UI.ViewModels;
using Xunit;

namespace LightCrosshair.UI.Tests;

public class GameCodeTests
{
    // CS2 samples and expected values from csgo-sharecode's test suite (MIT, Copyright (c) 2017-present AkiVer).
    [Theory]
    [InlineData("CSvbPubOq37zTGqtsPTP5QTrp5CB4xFXiKRLfzJsm49ZRe", "2 True False False 0 255,0,0,255 0 5 1 768")]
    [InlineData("CSAB6Oby2JUDOrBRy4jRcsR6JOQdhbszKF9GuKQGhKVwAc", "9 False True True 2 10,20,30,200 -7 255 12 1440")]
    [InlineData("CS7uw3wMkJBJ4rMDLEaYbyfTJFFPvkLAhOmBFi8zOM6H2d", "9 False False False 2 1,2,3,4 -3840 9 32 240")]
    [InlineData("CSGO-Cn37R-YE7vo-pLCAL-aURmZ-z6zkG", "2 True True False 1 175,81,213,137 -1.3 4.6 1.2 480")]
    [InlineData("CSGO-MnUCC-89iG7-2cVar-wy7Yn-amCpF", "6 True False False 1 252,15,192,255 4 8 3 1080")]
    [InlineData("CSGO-G8oAC-RyvWc-Hi3CZ-voSwn-QJbfE", "8 True False False 1 124,57,57,255 25 7 20 768")]
    public void Cs2CodesDecodeLikeTheReferenceLibrary(string code, string expected)
    {
        var c = GameCodes.DecodeCs2(code);
        Assert.Equal(expected, FormattableString.Invariant(
            $"{c.Style} {c.Dot} {c.TStyle} {c.FollowRecoil} {c.OutlineMode} {c.Red},{c.Green},{c.Blue},{c.Alpha} {c.Gap} {c.Length} {c.Thickness} {c.ScreenHeight}"));
    }

    [Theory]
    [InlineData("CSGO-L9spZ-ihuov-cyhtE-kxbqa-FkBAA")]
    [InlineData("CSGO-eRqP8-AkrwM-3Wsqh-pKDTh-eAPtQ")]
    [InlineData("CSuZhVyU8icUwjTjopBSVi6ctEbq5GiOXJBRdC6LNLKaFL")]
    [InlineData("CSkSCHQKunGr2yPsJr2U3RTd8ycMA2pEs9jWnxK5KjMmWL")]
    [InlineData("CSoQhciXBHZUKAbfexZBeMWFKxkrXL5MLumDLj3JYW4snP")]
    [InlineData("CSGO-12345-12345-12345-12345-1234")]
    [InlineData("0;P;c")]
    [InlineData("0;P;0l;abc")]
    public void BrokenGameCodesAreRejected(string code) =>
        Assert.Throws<FormatException>(() => GameCodes.TryConvert(code, 1080, out _));

    [Theory]
    [InlineData("LC2:abc")]
    [InlineData("hello")]
    [InlineData("")]
    public void OtherTextIsLeftToTheCore(string text) => Assert.False(GameCodes.TryConvert(text, 1080, out _));

    [Fact]
    public void Cs2PixelSizesFollowTheMonitorHeight()
    {
        // Static-arm sample: length 255, thickness 12, T shape, dot off, made on a 1440 screen.
        Assert.True(GameCodes.TryConvert("CSAB6Oby2JUDOrBRy4jRcsR6JOQdhbszKF9GuKQGhKVwAc", 720, out var game));
        var arms = Assert.Single(game!.Design.Layers);
        Assert.Equal((LayerKind.Arms, 128, 6, 0), (arms.Kind, arms.Length, arms.Thickness, arms.Gap));
        Assert.Equal(ArmMask.All & ~ArmMask.Top, arms.Arms);
        Assert.Contains(game.Notes, n => n.Key == "GameCode_Note_Scaled" && n.Arg == "1440");
        Assert.Contains(game.Notes, n => n.Key == "GameCode_Note_NegativeGap");
    }

    [Fact]
    public void ValorantLinesAndDotAreConverted()
    {
        Assert.True(GameCodes.TryConvert("0;P;c;5;h;0;d;1;z;3;0l;4;0o;2;0a;1;0f;0;1b;0", 1440, out var game));
        var (arms, dot) = (game!.Design.Layers[0], game.Design.Layers[1]);
        Assert.Equal((LayerKind.Arms, "#00FFFF", 4, 2, 2, 1.0, false), (arms.Kind, arms.Color, arms.Length, arms.Thickness, arms.Gap, arms.Opacity, arms.Outline));
        Assert.Equal((LayerKind.Box, 3, 3), (dot.Kind, dot.Length, dot.Thickness));
        Assert.Equal(["GameCode_Note_Verify"], game.Notes.Select(n => n.Key));
    }

    [Fact]
    public void ValorantDefaultsAndUnconvertedPartsAreReported()
    {
        Assert.True(GameCodes.TryConvert("0", 1080, out var plain));
        Assert.Equal([(2, 10), (6, 3)], plain!.Design.Layers.Select(l => (l.Length, l.Gap)));
        Assert.True(GameCodes.TryConvert("0;P;c;8;u;12ABEFFF;0g;1;0v;9;1b;0;zz;1;A;c;1;S;c;4", 1080, out var rest));
        Assert.All(rest!.Design.Layers, layer => Assert.Equal("#12ABEF", layer.Color));
        Assert.Equal([6, 9], rest.Design.Layers.Select(l => l.Length));
        var keys = rest.Notes.Select(n => n.Key).ToList();
        Assert.Contains("GameCode_Note_Ads", keys);
        Assert.Contains("GameCode_Note_Sniper", keys);
        Assert.Contains(rest.Notes, n => n.Key == "GameCode_Note_Unknown" && n.Arg == "zz");
    }

    [Fact]
    public async Task PastingAGameCodeOpensADraftAndListsTheDifferences()
    {
        var core = new FakeCoreClient(new InlineMarshaler()); await core.ConnectAsync();
        var ui = new FakeUi { Clipboard = "0;P;c;5" };
        var studio = new StudioViewModel(core, ui);
        var library = new LibraryViewModel(core, ui, studio);
        bool opened = false; library.EditOpened = () => { opened = true; return Task.CompletedTask; };
        int saved = core.Snapshot!.Store.Crosshairs.Count;

        await library.PasteCodeCommand.ExecuteAsync(null);

        Assert.True(opened);
        Assert.True(studio.IsDirty);
        Assert.Equal(GameCodes.Valorant, studio.DesignName);
        Assert.Equal(saved, core.Snapshot.Store.Crosshairs.Count);
        Assert.Contains(Loc.Instance["GameCode_Note_Verify"], Assert.Single(ui.Notices));

        await studio.PasteCodeAsync("CSkSCHQKunGr2yPsJr2U3RTd8ycMA2pEs9jWnxK5KjMmWL");
        Assert.Equal(Loc.Instance["GameCode_Error"], studio.Error);

        library.OpenGalleryCommand.Execute(null);
        Assert.Equal(LibraryViewModel.GalleryUrl, Assert.Single(ui.OpenedUrls));
    }
}
