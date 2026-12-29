using System;
using System.Drawing;
using System.IO;
using System.Text.Json;
using LightCrosshair.Contracts;
using LightCrosshair.Core;
using Xunit;

namespace LightCrosshair.Tests;

public class GlowTests
{
    private readonly LayerRenderer _renderer = new(Path.GetTempPath());

    private static CrosshairDesign Dot(int glow, string? color = null, double scale = 1, double opacity = 1) => new()
    {
        Name = "Halo", AntiAlias = false, Scale = scale,
        Layers = [new() { Kind = LayerKind.Box, Length = 4, Thickness = 2, Gap = 0, Color = "#FF0000", Glow = glow, GlowColor = color, Opacity = opacity }],
    };

    [Fact]
    public void GlowFadesOutAroundTheShapeAndStopsPastItsRadius()
    {
        using var bitmap = _renderer.Render(Dot(4, "#0000FF"), 32);
        // The 4 px box covers 14..17.
        Assert.Equal(Color.FromArgb(255, 255, 0, 0), bitmap.GetPixel(17, 16));
        int near = bitmap.GetPixel(18, 16).A, far = bitmap.GetPixel(21, 16).A;
        Assert.True(near > far && far > 0);
        Assert.True(bitmap.GetPixel(18, 16).B > 200);
        Assert.Equal(0, bitmap.GetPixel(22, 16).A);
        Assert.Equal(near, bitmap.GetPixel(13, 16).A);
        Assert.Equal(near, bitmap.GetPixel(16, 18).A);
    }

    [Fact]
    public void GlowWithoutAColorFollowsTheLayerAndSharesItsOpacity()
    {
        using var bitmap = _renderer.Render(Dot(4, opacity: .5), 32);
        Assert.InRange(bitmap.GetPixel(16, 16).A, 126, 128);
        var halo = bitmap.GetPixel(18, 16);
        Assert.InRange(halo.A, 1, 126);
        Assert.True(halo.R > 0 && halo.B == 0);
    }

    [Fact]
    public void BoundsGrowByTheScaledRadius()
    {
        var plain = _renderer.Bounds(Dot(0));
        var glowing = _renderer.Bounds(Dot(4));
        Assert.Equal(Rectangle.Inflate(plain, 4, 4), glowing);
        Assert.Equal(Rectangle.Inflate(_renderer.Bounds(Dot(0, scale: 2)), 8, 8), _renderer.Bounds(Dot(4, scale: 2)));
    }

    [Fact]
    public void OldDesignsStayTheSameAndNewOnesStayReadableByOldVersions()
    {
        var design = Dot(0);
        var json = JsonSerializer.Serialize(design, ContractJson.Options);
        Assert.DoesNotContain("glow", json, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0, JsonSerializer.Deserialize<CrosshairDesign>(json, ContractJson.Options)!.Layers[0].Glow);

        var shared = ShareCode.Decode(ShareCode.Encode(Dot(6, "#00ff00"), Path.GetTempPath()), Path.GetTempPath());
        Assert.Equal((6, "#00FF00"), (shared.Layers[0].Glow, shared.Layers[0].GlowColor));

        // What a 2.1 does with a property it does not know: skip it.
        var newer = json.Replace("\"outline\":", "\"somethingNewer\":3,\"outline\":");
        Assert.NotEqual(json, newer);
        Assert.NotNull(JsonSerializer.Deserialize<CrosshairDesign>(newer, ContractJson.Options));
    }

    [Fact]
    public void ValidationKeepsTheRadiusInRange()
    {
        Assert.Equal(16, Validation.Design(Dot(99), Path.GetTempPath()).Layers[0].Glow);
        Assert.Equal(0, Validation.Design(Dot(-1), Path.GetTempPath()).Layers[0].Glow);
        Assert.ThrowsAny<Exception>(() => Validation.Design(Dot(2, "blue"), Path.GetTempPath()));
    }
}
