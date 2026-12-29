using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using LightCrosshair.Core;
using Xunit;

namespace LightCrosshair.Tests;

public class GalleryTests
{
    private const int Size = 64;

    private sealed record Entry(string Id, string Name, List<string> Tags, string Code);

    private static readonly JsonSerializerOptions Options = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true };

    /// <summary>With LIGHTCROSSHAIR_WRITE_GALLERY=1 the previews are rewritten, and an empty gallery is filled from the presets.</summary>
    [Fact]
    public void EveryGalleryCodeDecodesAndMatchesItsPreview()
    {
        string root = AppContext.BaseDirectory;
        while (!Directory.Exists(Path.Combine(root, "docs", "gallery"))) root = Path.GetDirectoryName(root)!;
        string gallery = Path.Combine(root, "docs", "gallery"), data = Path.Combine(gallery, "gallery.json");
        bool write = Environment.GetEnvironmentVariable("LIGHTCROSSHAIR_WRITE_GALLERY") == "1";
        string images = Path.GetTempPath();
        if (write && !File.Exists(data))
        {
            // Share codes cannot carry images.
            var presets = PresetCatalog.Entries.Where(p => !p.Tags.Contains("image")).Select(p => new Entry(p.Design.Id["preset-".Length..], p.Design.Name, p.Tags, ShareCode.Encode(p.Design, images)));
            File.WriteAllText(data, JsonSerializer.Serialize(presets, Options) + "\n");
        }

        var entries = JsonSerializer.Deserialize<List<Entry>>(File.ReadAllText(data), Options)!;
        Assert.NotEmpty(entries);
        Assert.Equal(entries.Count, entries.Select(e => e.Id).Distinct().Count());
        var renderer = new LayerRenderer(images);
        foreach (var entry in entries)
        {
            Assert.Matches(new Regex("^[a-z0-9-]{1,64}$"), entry.Id);
            var design = ShareCode.Decode(entry.Code, images);
            var bounds = renderer.Bounds(design);
            Assert.True(bounds.Left >= -Size / 2 && bounds.Top >= -Size / 2 && bounds.Right <= Size / 2 && bounds.Bottom <= Size / 2, entry.Id + " does not fit the preview");
            string file = Path.Combine(gallery, "images", entry.Id + ".png");
            using var drawn = renderer.Render(design, Size, "#0E0F11");
            if (write) { Directory.CreateDirectory(Path.GetDirectoryName(file)!); drawn.Save(file, System.Drawing.Imaging.ImageFormat.Png); }
            using var stored = new Bitmap(file);
            Assert.Equal(drawn.Size, stored.Size);
            // Antialiasing may differ slightly between Windows versions.
            int different = 0;
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    Color a = drawn.GetPixel(x, y), b = stored.GetPixel(x, y);
                    if (Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B) > 24) different++;
                }
            Assert.True(different <= 16, entry.Id + " preview is out of date");
        }
    }
}
