using System;
using System.Drawing;
using System.IO;
using LightCrosshair.Contracts;
using LightCrosshair.Core;
using Xunit;

namespace LightCrosshair.Tests;

public class CrosshairSymmetryTests
{
    private readonly LayerRenderer _renderer = new(Path.GetTempPath());

    // Every built-in shape must mirror exactly around its own center, for odd and even strokes.
    [Theory]
    [InlineData(LayerKind.Arms, false)] [InlineData(LayerKind.Arms, true)]
    [InlineData(LayerKind.Dot, false)] [InlineData(LayerKind.Dot, true)]
    [InlineData(LayerKind.Ring, false)] [InlineData(LayerKind.Ring, true)]
    [InlineData(LayerKind.Box, false)] [InlineData(LayerKind.Box, true)]
    public void ShapesAreMirrorSymmetricAroundTheirCenter(LayerKind kind, bool smooth)
    {
        foreach (int thickness in new[] { 1, 2, 3, 4, 5, 6 })
            foreach (int gap in new[] { 0, 1, 2, 3, 4, 7 })
                foreach (int length in new[] { 5, 8, 11, 16 })
                {
                    var layer = new CrosshairLayer { Kind = kind, Thickness = thickness, Gap = gap, Length = length, Outline = gap % 2 == 1 };
                    using var bitmap = _renderer.Render(new CrosshairDesign { AntiAlias = smooth, Layers = [layer] }, 96);
                    // Center in pixel units: 48 + .5 (odd) or 48 (even); a mirrored pixel index is 2c - 1 - x.
                    int twice = 2 * 48 + (int)(LayerRenderer.Center(layer) * 2) - 1;
                    for (int y = 0; y < 96; y++)
                        for (int x = 0; x < 96; x++)
                        {
                            int mx = twice - x, my = twice - y;
                            if (mx is < 0 or >= 96 || my is < 0 or >= 96) continue;
                            int a = bitmap.GetPixel(x, y).A;
                            Assert.True(Math.Abs(a - bitmap.GetPixel(mx, y).A) <= 2, $"{kind} t={thickness} gap={gap} len={length} smooth={smooth}: x mirror at ({x},{y})");
                            Assert.True(Math.Abs(a - bitmap.GetPixel(x, my).A) <= 2, $"{kind} t={thickness} gap={gap} len={length} smooth={smooth}: y mirror at ({x},{y})");
                        }
                }
    }

    // A chevron mirrors across its axis only: left/right when upright or inverted, up/down on its side.
    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void ChevronsMirrorAcrossTheirAxisAndTurnWithoutDistortion(bool smooth)
    {
        foreach (int thickness in new[] { 1, 2, 3, 4, 5, 6, 20 })
            foreach (int gap in new[] { 0, 3 })
                foreach (int length in new[] { 1, 5, 8 })
                {
                    var layer = new CrosshairLayer { Kind = LayerKind.Chevron, Thickness = thickness, Gap = gap, Length = length, Outline = gap == 3, OutlineThickness = 2 };
                    var design = new CrosshairDesign { AntiAlias = smooth, Layers = [layer] };
                    var turns = new Bitmap[4];
                    try
                    {
                        for (int i = 0; i < 4; i++)
                        {
                            layer.Rotation = i * 90;
                            turns[i] = _renderer.Render(design, 128);
                            var bounds = _renderer.Bounds(design);
                            for (int y = 0; y < 128; y++) for (int x = 0; x < 128; x++)
                                if (turns[i].GetPixel(x, y).A > 0) Assert.True(bounds.Contains(x - 64, y - 64), $"t={thickness} gap={gap} len={length} turn={i}: ({x},{y}) outside {bounds}");
                        }
                        int twice = 2 * 64 + (int)(LayerRenderer.Center(layer) * 2) - 1, drawn = 0;
                        for (int y = 2; y < 128; y++)
                            for (int x = 2; x < 128; x++)
                            {
                                var pixel = turns[0].GetPixel(x, y);
                                if (pixel.A > 0) drawn++;
                                Assert.Equal(pixel, turns[0].GetPixel(twice - x, y));
                                Assert.Equal(pixel, turns[1].GetPixel(twice - y, x));
                                Assert.Equal(pixel, turns[2].GetPixel(twice - x, twice - y));
                                Assert.Equal(pixel, turns[3].GetPixel(y, twice - x));
                            }
                        Assert.True(drawn > 0);
                    }
                    finally { foreach (var bitmap in turns) bitmap?.Dispose(); }
                }
    }

    // The overlay origin is width / 2: on an even-sized monitor the true center is that pixel corner, on an odd one
    // it is half a pixel further. A shape is exact when its parity matches, and half a pixel off otherwise; never more.
    [Theory]
    [InlineData(96)] [InlineData(97)]
    public void ShapesSitOnTheScreenCenterOrHalfAPixelFromIt(int screen)
    {
        foreach (LayerKind kind in new[] { LayerKind.Arms, LayerKind.Dot, LayerKind.Ring, LayerKind.Box, LayerKind.Chevron })
            foreach (bool smooth in new[] { false, true })
                for (int size = 1; size <= 8; size++)
                {
                    var layer = kind is LayerKind.Arms or LayerKind.Chevron
                        ? new CrosshairLayer { Kind = kind, Thickness = size, Length = 8, Gap = 2 }
                        : new CrosshairLayer { Kind = kind, Length = size, Thickness = 2, Gap = 0 };
                    using var bitmap = _renderer.Render(new CrosshairDesign { AntiAlias = smooth, Layers = [layer] }, screen);
                    int left = screen, right = -1, top = screen, bottom = -1;
                    for (int y = 0; y < screen; y++)
                        for (int x = 0; x < screen; x++)
                            if (bitmap.GetPixel(x, y).A > 0) { left = Math.Min(left, x); right = Math.Max(right, x); top = Math.Min(top, y); bottom = Math.Max(bottom, y); }
                    double off = (size & 1) == (screen & 1) ? 0 : .5;
                    Assert.True(Math.Abs((left + right + 1) / 2.0 - screen / 2.0) == off, $"{kind} size={size} smooth={smooth} screen={screen}: x {left}..{right}");
                    if (kind != LayerKind.Chevron) Assert.True(Math.Abs((top + bottom + 1) / 2.0 - screen / 2.0) == off, $"{kind} size={size} smooth={smooth} screen={screen}: y {top}..{bottom}");
                }
    }

    [Theory]
    [InlineData(6, 6)] [InlineData(5, 5)] [InlineData(6, 3)]
    public void ImagesKeepTheirCenterThroughQuarterTurns(int width, int height)
    {
        string directory = Directory.CreateTempSubdirectory().FullName;
        try
        {
            using (var image = new Bitmap(width, height))
            {
                using (var g = Graphics.FromImage(image)) g.Clear(Color.White);
                image.Save(Path.Combine(directory, "block.png"));
            }
            var renderer = new LayerRenderer(directory);
            foreach (int rotation in new[] { 0, 90, 180, 270 })
            {
                using var bitmap = renderer.Render(new CrosshairDesign { AntiAlias = false, Layers = [new() { Kind = LayerKind.Image, ImageFile = "block.png", Rotation = rotation }] }, 32);
                int w = rotation % 180 == 0 ? width : height, h = rotation % 180 == 0 ? height : width;
                for (int y = 0; y < 32; y++)
                    for (int x = 0; x < 32; x++)
                        Assert.True((bitmap.GetPixel(x, y).A > 0) == (x >= 16 - w / 2 && x < 16 - w / 2 + w && y >= 16 - h / 2 && y < 16 - h / 2 + h), $"{width}x{height} at {rotation}: ({x},{y})");
            }
        }
        finally { Directory.Delete(directory, true); }
    }

    [Fact]
    public void ChevronTipSitsGapPixelsBelowTheCenter()
    {
        using var bitmap = _renderer.Render(new CrosshairDesign { AntiAlias = false, Layers = [new() { Kind = LayerKind.Chevron, Length = 4, Thickness = 1, Gap = 0 }] }, 32);
        for (int y = 0; y < 32; y++) for (int x = 0; x < 32; x++)
        {
            int leg = Math.Abs(x - 16);
            Assert.Equal(leg < 4 && y == 16 + leg ? 255 : 0, bitmap.GetPixel(x, y).A);
        }
    }

    [Theory]
    [InlineData(2, 40)] [InlineData(20, 40)] [InlineData(64, 60)] [InlineData(64, 8)]
    public void ChevronTipKeepsTheGapWithAndWithoutSmoothEdges(int thickness, int length)
    {
        foreach (bool smooth in new[] { false, true })
        {
            using var bitmap = _renderer.Render(new CrosshairDesign { AntiAlias = smooth, Layers = [new() { Kind = LayerKind.Chevron, Length = length, Thickness = thickness, Gap = 4 }] }, 256);
            int top = 0;
            while (bitmap.GetPixel(128, top).A == 0) top++;
            Assert.Equal(128 + 4, top);
        }
    }

    [Fact]
    public void EvenStrokeArmsKeepTheSameGapOnBothSides()
    {
        var layer = new CrosshairLayer { Thickness = 2, Gap = 4, Length = 6, Arms = ArmMask.Left | ArmMask.Right };
        using var bitmap = _renderer.Render(new CrosshairDesign { AntiAlias = false, Layers = [layer] }, 64);
        // The 2 px stroke covers rows 31-32, so the center is the corner at x = 32: four empty columns each side.
        int lastLeft = -1, firstRight = -1;
        for (int x = 0; x < 64; x++) if (bitmap.GetPixel(x, 32).A > 0) { if (x < 32) lastLeft = x; else if (firstRight < 0) firstRight = x; }
        Assert.Equal(32 - 4 - 1, lastLeft);
        Assert.Equal(32 + 4, firstRight);
    }

    [Fact]
    public void SmoothEdgesRoundTheArmEnds()
    {
        var layer = new CrosshairLayer { Thickness = 4, Gap = 3, Length = 10 };
        using var crisp = _renderer.Render(new CrosshairDesign { AntiAlias = false, Layers = [layer] }, 64);
        using var smooth = _renderer.Render(new CrosshairDesign { AntiAlias = true, Layers = [layer] }, 64);
        int differences = 0;
        for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++) if (crisp.GetPixel(x, y).A != smooth.GetPixel(x, y).A) differences++;
        Assert.True(differences >= 16, $"Smooth edges changed only {differences} pixels");
        // The outer corner of the right arm is rounded off; the middle of the arm stays solid.
        Assert.Equal(255, crisp.GetPixel(32 + 3 + 9, 30).A);
        Assert.True(smooth.GetPixel(32 + 3 + 9, 30).A < 255);
        Assert.Equal(255, smooth.GetPixel(32 + 3 + 5, 32).A);
    }
}
