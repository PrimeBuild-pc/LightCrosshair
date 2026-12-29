using LightCrosshair.Contracts;
using Xunit;

namespace LightCrosshair.Tests;

public sealed class ExclusiveFullscreenTests
{
    [Fact]
    public void WarnsOnceForConfiguredGamesInExclusiveModeOnly()
    {
        var document = new StoreDocument { GameProfiles = [new() { ProcessName = "mygame.exe", Name = "My game" }] };
        Assert.Equal("My game", Form1.ExclusiveGameName(document, "mygame.exe", 3));
        // 2 is a borderless or F11 fullscreen window, 5 the normal desktop: neither is exclusive.
        Assert.Null(Form1.ExclusiveGameName(document, "mygame.exe", 2));
        Assert.Null(Form1.ExclusiveGameName(document, "mygame.exe", 5));
        Assert.Null(Form1.ExclusiveGameName(document, "notepad.exe", 3));
        document.ExclusiveFullscreenNotified.Add("mygame.exe");
        Assert.Null(Form1.ExclusiveGameName(document, "mygame.exe", 3));
    }
}
