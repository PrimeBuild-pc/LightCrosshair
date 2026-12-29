using System.Security.Cryptography;
using LightCrosshair.Contracts;

namespace LightCrosshair.Core;

internal static class PresetCatalog
{
    // Stored image name -> embedded resource. Declared before Entries: Build fills it.
    private static readonly Dictionary<string, string> ImageResources = new();
    public static IReadOnlyList<PresetEntry> Entries { get; } = Build();

    /// <summary>Writes the images used by the image presets into the store, where designs look for them.</summary>
    public static void ExtractImages(string directory)
    {
        Directory.CreateDirectory(directory);
        foreach (var (file, resource) in ImageResources)
        {
            string path = Path.Combine(directory, file);
            byte[] bytes = Resource(resource);
            if (!File.Exists(path) || new FileInfo(path).Length != bytes.Length) File.WriteAllBytes(path, bytes);
        }
    }

    private static IReadOnlyList<PresetEntry> Build()
    {
        var presets = new List<PresetEntry>();
        Add("Classic Cross", [Arms(8, 2, 4)], "cross", "minimal");
        Add("Micro Dot", [Shape(LayerKind.Dot, 2)], "dot", "minimal");
        Add("Fine Cross", [Arms(6, 1, 3)], "cross", "minimal");
        Add("Compact Cross", [Arms(4, 2, 2)], "cross", "minimal");
        Add("Long Cross", [Arms(16, 1, 5)], "cross", "minimal");
        Add("Bold Cross", [Arms(10, 4, 4, true)], "cross", "outlined", "high-visibility");
        Add("Open Cross", [Arms(6, 2, 10)], "cross", "minimal");
        Add("Center Cross", [Arms(5, 1, 0)], "cross", "minimal");
        Add("Cross and Dot", [Arms(8, 1, 5), Shape(LayerKind.Dot, 3)], "cross", "dot");
        Add("Outlined Cross", [Arms(8, 2, 4, true)], "cross", "outlined");
        Add("Small T", [T(6, 1, 3)], "t", "minimal");
        Add("Wide T", [T(12, 2, 4)], "t");
        Add("T and Dot", [T(8, 2, 5), Shape(LayerKind.Dot, 2)], "t", "dot");
        Add("Fine X", [X(7, 1, 3)], "x", "minimal");
        Add("Open X", [X(10, 2, 7)], "x");
        Add("Outlined X", [X(9, 2, 4, true)], "x", "outlined");
        Add("X and Dot", [X(8, 1, 5), Shape(LayerKind.Dot, 3)], "x", "dot");
        Add("Small Ring", [Shape(LayerKind.Ring, 12)], "circle", "minimal");
        Add("Fine Ring", [Shape(LayerKind.Ring, 24)], "circle", "minimal");
        Add("Ring and Dot", [Shape(LayerKind.Ring, 20), Shape(LayerKind.Dot, 3)], "circle", "dot");
        Add("Double Ring", [Shape(LayerKind.Ring, 26), Shape(LayerKind.Ring, 14)], "circle");
        Add("Ring and Cross", [Shape(LayerKind.Ring, 30), Arms(6, 1, 3)], "circle", "cross");
        Add("Outlined Ring", [Shape(LayerKind.Ring, 22, 2, true)], "circle", "outlined");
        Add("Small Box", [Shape(LayerKind.Box, 12)], "box", "minimal");
        Add("Bracket Box", [Box(26, 1, 12)], "box", "minimal");
        Add("Bold Brackets", [Box(30, 3, 14)], "box", "high-visibility");
        Add("Box and Dot", [Shape(LayerKind.Box, 20), Shape(LayerKind.Dot, 3)], "box", "dot");
        Add("Outlined Dot", [Shape(LayerKind.Dot, 5, 1, true)], "dot", "outlined");
        Add("Large Dot", [Shape(LayerKind.Dot, 8)], "dot", "high-visibility");
        Add("Vertical Guide", [new() { Arms = ArmMask.Top | ArmMask.Bottom, Length = 10, Thickness = 1, Gap = 5 }], "cross", "minimal");
        // Color follows the position in this list: append new presets, never insert.
        Add("Chevron", [Chevron(8, 2, 0)], "chevron", "minimal");
        Add("Chevron and Dot", [Chevron(9, 2, 5), Shape(LayerKind.Dot, 2)], "chevron", "dot");
        Add("Inverted Chevron", [Chevron(7, 3, 2, 180)], "chevron", "unusual");
        Add("Diamond Dot", [Diamond(7)], "dot", "unusual");
        Add("Halo Dot", [Halo(13), Shape(LayerKind.Dot, 5)], "dot", "circle");
        Add("Stub Cross", [Arms(3, 3, 5)], "cross", "minimal");
        Add("Single Arm", [Arms(11, 2, 3, ArmMask.Bottom)], "minimal", "unusual");
        Add("Corner", [Arms(9, 2, 2, ArmMask.Right | ArmMask.Bottom)], "minimal", "unusual");
        Add("Side Bars", [Arms(9, 2, 6, ArmMask.Left | ArmMask.Right)], "minimal", "unusual");
        Add("Inverted T", [Arms(9, 2, 4, ArmMask.All & ~ArmMask.Bottom)], "t");
        Add("Half X", [HalfX(9, 2, 3)], "x", "unusual");
        Add("X in Ring", [Shape(LayerKind.Ring, 27), X(5, 1, 3)], "x", "circle");
        Add("Ring and T", [Shape(LayerKind.Ring, 32, 2), T(7, 2, 4)], "circle", "t");
        Add("Target", [Shape(LayerKind.Ring, 31), Shape(LayerKind.Ring, 17), Shape(LayerKind.Dot, 5)], "circle", "dot");
        // Kenney Crosshair Pack, CC0 (docs/THIRD_PARTY_NOTICES.md): the white, dark-outlined variant.
        Image("Split Plus", 2);
        Image("Triple Dot", 3);
        Image("Broken Ring Plus", 10);
        Image("Side Arcs", 11);
        Image("Offset Arcs", 14);
        Image("Wide Hexagon", 17);
        Image("Chevron Brackets", 19);
        Image("Segmented Target", 32);
        Image("Ranged Circle", 34);
        Image("Tapered X", 38);
        Image("Double Arrows", 45);
        Image("Cross Cluster", 49);
        Image("Braced Target", 50);
        Image("Triangle", 55);
        Image("Tri Spoke", 56);
        Image("Braced Triangle", 57);
        Image("Tri Ring", 58);
        Image("Stacked Chevrons", 65);
        Image("Arc Target", 72);
        Image("Inward Arrows", 93);
        Image("Range Ladder", 97);
        Image("Notched Frame", 101);
        Image("Notched Circle", 106);
        Image("Converging Arrows", 114);
        Image("Octagon Dot", 121);
        Image("Side Wedges", 135);
        Image("Side Pointers", 136);
        Image("Arrow Compass", 141);
        Image("Side Ladders", 151);
        Image("Range Bars", 155);
        Image("Lock On", 161);
        Image("Scope X", 163);
        Image("Thick Arcs", 165);
        Image("Knurled Ring", 166);
        Image("Three Pointers", 170);
        Image("Wings", 181);
        Image("Split Rail", 183);
        Image("Angle Ring", 186);
        Image("Double Angles", 188);
        Image("Arrow Tips", 191);
        return presets.AsReadOnly();

        void Image(string name, int number)
        {
            string resource = $"presets.crosshair-{number:D3}.png";
            // Image layers need a 32 hex digit name; deriving it from the content keeps it stable.
            string file = Convert.ToHexStringLower(SHA256.HashData(Resource(resource)))[..32] + ".png";
            ImageResources.Add(file, resource);
            Add(name, [new() { Kind = LayerKind.Image, ImageFile = file }], "image");
        }

        void Add(string name, List<CrosshairLayer> layers, params string[] tags)
        {
            string id = "preset-" + name.ToLowerInvariant().Replace(' ', '-');
            string[] palette = ["#FFFFFF", "#00FF00", "#FFFF00", "#00FFFF", "#FF00FF", "#FF0000"];
            string color = palette[presets.Count % palette.Length];
            for (int i = 0; i < layers.Count; i++)
            {
                layers[i].Id = id + "-" + i; layers[i].Name = layers[i].Kind.ToString();
                layers[i].Color = color;
            }
            presets.Add(new() { Design = new() { Id = id, Name = name, AntiAlias = false, SourcePresetId = id, UpdatedAt = default, Layers = layers }, Tags = tags.ToList() });
        }
    }
    private static byte[] Resource(string name)
    {
        using var stream = typeof(PresetCatalog).Assembly.GetManifestResourceStream(name)!;
        using var bytes = new MemoryStream();
        stream.CopyTo(bytes);
        return bytes.ToArray();
    }
    private static CrosshairLayer Arms(int length, int thickness, int gap, bool outline = false) => new() { Length = length, Thickness = thickness, Gap = gap, Outline = outline, Color = "#00FFFF" };
    private static CrosshairLayer Arms(int length, int thickness, int gap, ArmMask arms) { var l = Arms(length, thickness, gap); l.Arms = arms; return l; }
    private static CrosshairLayer HalfX(int length, int thickness, int gap) { var l = X(length, thickness, gap); l.Arms = ArmMask.Top | ArmMask.Bottom; return l; }
    private static CrosshairLayer Chevron(int length, int thickness, int gap, double rotation = 0) => new() { Kind = LayerKind.Chevron, Length = length, Thickness = thickness, Gap = gap, Rotation = rotation };
    private static CrosshairLayer Diamond(int side) => new() { Kind = LayerKind.Box, Length = side, Thickness = side, Gap = 0, Rotation = 45 };
    private static CrosshairLayer Halo(int diameter) { var l = Shape(LayerKind.Ring, diameter); l.Opacity = .5; return l; }
    private static CrosshairLayer T(int length, int thickness, int gap) { var l = Arms(length, thickness, gap); l.Arms &= ~ArmMask.Top; return l; }
    private static CrosshairLayer X(int length, int thickness, int gap, bool outline = false) { var l = Arms(length, thickness, gap, outline); l.Rotation = 45; return l; }
    private static CrosshairLayer Shape(LayerKind kind, int length, int thickness = 1, bool outline = false) => new() { Kind = kind, Length = length, Thickness = thickness, Gap = 0, Outline = outline };
    private static CrosshairLayer Box(int length, int thickness, int gap) => new() { Kind = LayerKind.Box, Length = length, Thickness = thickness, Gap = gap };
}
