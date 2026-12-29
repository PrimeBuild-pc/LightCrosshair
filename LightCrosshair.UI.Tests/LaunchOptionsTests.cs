using LightCrosshair.UI.Services;
using Xunit;

namespace LightCrosshair.UI.Tests;

public class LaunchOptionsTests
{
    [Fact]
    public void LaunchOptionsParsePageSuggestAndFlags()
    {
        var options = LaunchOptions.Parse(["--page", "games", "--suggest", "cs2.exe", "--fake-core", "--screenshots", "C:\\shots"]);
        Assert.Equal("games", options.Page);
        Assert.Equal("cs2.exe", options.Suggest);
        Assert.True(options.FakeCore);
        Assert.Equal("C:\\shots", options.ScreenshotsDirectory);

        var fallback = LaunchOptions.Parse(["--page", "nope"]);
        Assert.Equal("studio", fallback.Page);
        Assert.False(fallback.FakeCore);
    }
}
