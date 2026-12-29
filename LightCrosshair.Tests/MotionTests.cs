using System;
using System.Drawing;
using System.Linq;
using LightCrosshair.Contracts;
using LightCrosshair.Core;
using Xunit;

namespace LightCrosshair.Tests;

public sealed class MotionTests
{
    [Fact]
    public void Both_Features_Are_Off_By_Default()
    {
        Assert.False(new AppSettings().MotionDots.Enabled);
        Assert.False(new GameProfile().FollowCursor);
    }

    [Theory]
    [InlineData(MotionDotsLayout.Sides, 6)]
    [InlineData(MotionDotsLayout.Corners, 4)]
    public void Dots_Stay_Inside_The_Area_Away_From_Its_Center(MotionDotsLayout layout, int count)
    {
        var area = new Rectangle(-1920, 100, 1920, 1080);
        var dots = MotionDots.Layout(area, new() { Layout = layout, Size = 32 });
        Assert.Equal(count, dots.Distinct().Count());
        var middle = Rectangle.Inflate(area, -area.Width / 4, 0);
        Assert.All(dots, dot => { Assert.True(area.Contains(dot)); Assert.False(middle.IntersectsWith(dot)); });
    }

    [Fact]
    public void Validation_Clamps_And_Restores_Motion_Dots()
    {
        var design = new CrosshairDesign { Id = "a" };
        var settings = new AppSettings { DefaultCrosshairId = "a", MotionDots = new() { Size = 500, Opacity = 0 } };
        var result = Validation.Settings(settings, [design]);
        Assert.Equal(32, result.MotionDots.Size);
        Assert.Equal(10, result.MotionDots.Opacity);
        settings.MotionDots = null!;
        Assert.False(Validation.Settings(settings, [design]).MotionDots.Enabled);
        settings.MotionDots = new() { Layout = (MotionDotsLayout)9 };
        Assert.ThrowsAny<Exception>(() => Validation.Settings(settings, [design]));
    }
}
