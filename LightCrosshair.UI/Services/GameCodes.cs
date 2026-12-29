using System.Globalization;
using System.Numerics;
using System.Text.RegularExpressions;
using LightCrosshair.UI.Localization;

namespace LightCrosshair.UI.Services;

/// <summary>Something a game code holds that the imported design does not reproduce exactly. Key is a resource string.</summary>
public sealed record GameNote(string Key, string Arg = "");

public sealed record GameCode(string Game, CrosshairDesign Design, IReadOnlyList<GameNote> Notes);

/// <summary>Turns CS2 and Valorant crosshair codes into designs. Pixel values are converted on a best-effort basis: the games do not publish their geometry.</summary>
public static partial class GameCodes
{
    public const string Cs2 = "CS2", Valorant = "Valorant";
    private const int MaxText = 512;

    /// <summary>False when the text is not a game code (an LC2 share code, for one). Throws FormatException for a game code that cannot be read.</summary>
    public static bool TryConvert(string? text, int screenHeight, out GameCode? code)
    {
        code = null;
        text = text?.Trim() ?? "";
        bool cs = text.StartsWith("CSGO", StringComparison.Ordinal) || (text.StartsWith("CS", StringComparison.Ordinal) && text.Length == 46);
        if (!cs && text != "0" && !text.StartsWith("0;", StringComparison.Ordinal)) return false;
        if (text.Length > MaxText) throw new FormatException("Code too long.");
        var builder = new Builder(screenHeight > 0 ? screenHeight : 1080);
        if (cs) ConvertCs2(DecodeCs2(text), builder);
        else ConvertValorant(text, builder);
        builder.Notes.Add(new("GameCode_Note_Verify"));
        code = new(cs ? Cs2 : Valorant, new CrosshairDesign { Name = cs ? Cs2 : Valorant, AntiAlias = false, Layers = builder.Layers }, builder.Notes.Distinct().ToList());
        return true;
    }

    /// <summary>Height of the primary monitor, the reference for CS2 pixel sizes.</summary>
    public static int ScreenHeight(Snapshot? snapshot) => snapshot?.Runtime.Monitors.FirstOrDefault(m => m.IsPrimary)?.Height ?? 1080;

    /// <summary>The differences from the game, one per line, in the interface language.</summary>
    public static string Describe(GameCode code) => string.Join("\n", code.Notes.Select(note => "\u2022 " + Loc.Instance.Format(note.Key, note.Arg)));

    private sealed class Builder(int screenHeight)
    {
        public int ScreenHeight { get; } = screenHeight;
        public List<CrosshairLayer> Layers { get; } = [];
        public List<GameNote> Notes { get; } = [];

        public void Note(string key, string arg = "") => Notes.Add(new(key, arg));

        public int Fit(double value, int minimum, int maximum)
        {
            int rounded = (int)Math.Round(value, MidpointRounding.AwayFromZero);
            if (rounded > maximum) Note("GameCode_Note_Clamped");
            return Math.Clamp(rounded, minimum, maximum);
        }

        public void Add(CrosshairLayer layer)
        {
            if (layer.Opacity > 0) Layers.Add(layer);
        }
    }

    // ---- CS2 ----
    // Share code decoding ported from csgo-sharecode (https://github.com/akiver/csgo-sharecode),
    // Copyright (c) 2017-present AkiVer, MIT License. See THIRD_PARTY_NOTICES.md.

    private const string Alphabet = "ABCDEFGHJKLMNOPQRSTUVWXYZabcdefhijkmnopqrstuvwxyz23456789";

    [GeneratedRegex("^CSGO(-?[ABCDEFGHJKLMNOPQRSTUVWXYZabcdefhijkmnopqrstuvwxyz23456789]{5}){5}$")]
    private static partial Regex LegacyCode();

    [GeneratedRegex("^CS[ABCDEFGHJKLMNOPQRSTUVWXYZabcdefhijkmnopqrstuvwxyz23456789]{44}$")]
    private static partial Regex CurrentCode();

    internal sealed record Cs2Crosshair
    {
        public int Style, Red, Green, Blue, Alpha, OutlineRed, OutlineGreen, OutlineBlue, OutlineAlpha, OutlineMode, ScreenHeight;
        public double Gap, Length, Thickness;
        public bool Dot, TStyle, FollowRecoil, Legacy;
    }

    internal static Cs2Crosshair DecodeCs2(string code)
    {
        if (CurrentCode().IsMatch(code)) return DecodeCurrent(Bytes(code[2..], 32));
        if (LegacyCode().IsMatch(code)) return DecodeLegacy(Bytes(code[4..].Replace("-", ""), 18));
        throw new FormatException("Not a CS2 share code.");
    }

    private static byte[] Bytes(string characters, int length)
    {
        var value = BigInteger.Zero;
        for (int i = characters.Length - 1; i >= 0; i--) value = value * Alphabet.Length + Alphabet.IndexOf(characters[i]);
        var raw = value.ToByteArray(isUnsigned: true, isBigEndian: true);
        if (raw.Length > length) throw new FormatException("Share code out of range.");
        var bytes = new byte[length];
        raw.CopyTo(bytes, length - raw.Length);
        if (bytes[0] != bytes.Skip(1).Sum(b => b) % 256) throw new FormatException("Share code checksum mismatch.");
        return bytes;
    }

    private static Cs2Crosshair DecodeCurrent(byte[] b)
    {
        int height = b[2] | b[3] << 8;
        if (b[1] != 1 || height == 0) throw new FormatException("Unknown CS2 crosshair version.");
        return new Cs2Crosshair
        {
            ScreenHeight = Math.Max(height, 240),
            Style = Math.Min(b[4] & 0x1f, 9),
            FollowRecoil = (b[4] & 0x20) != 0,
            Dot = (b[4] & 0x40) != 0,
            TStyle = (b[4] & 0x80) != 0,
            Red = b[5], Green = b[6], Blue = b[7], Alpha = b[8],
            OutlineRed = b[9], OutlineGreen = b[10], OutlineBlue = b[11], OutlineAlpha = b[12],
            OutlineMode = Math.Min(b[13] >> 6, 2),
            Thickness = Math.Min(b[13] & 0x3f, 32),
            Gap = Math.Clamp((int)(short)(b[14] | b[15] << 8), -3840, 3840),
            Length = b[16],
        };
    }

    private static Cs2Crosshair DecodeLegacy(byte[] b) => b[1] switch
    {
        // First CS:GO format: sizes in the old 480-line units, in tenths.
        1 => new Cs2Crosshair
        {
            Legacy = true,
            ScreenHeight = 480,
            Gap = (sbyte)b[2] / 10.0,
            Red = b[4], Green = b[5], Blue = b[6], Alpha = (b[13] >> 4 & 4) != 0 ? b[7] : 200,
            FollowRecoil = (b[8] >> 4 & 8) != 0,
            OutlineMode = (b[10] & 8) != 0 && b[3] > 0 ? 1 : 0,
            OutlineAlpha = 255,
            Thickness = b[12] / 10.0,
            Dot = (b[13] >> 4 & 1) != 0,
            TStyle = (b[13] >> 4 & 8) != 0,
            Style = (b[13] & 0xf) >> 1,
            Length = b[14] / 10.0,
        }.WithPreset(b[10] & 7),
        // Pixel formats written before the CS2 layout.
        3 or 4 => new Cs2Crosshair
        {
            ScreenHeight = b[14] | b[15] << 8,
            Style = Math.Min(b[2] & 0xf, 9),
            FollowRecoil = (b[2] & 0x10) != 0,
            Dot = (b[2] & 0x40) != 0,
            TStyle = (b[2] & 0x80) != 0,
            Red = b[3], Green = b[4], Blue = b[5], Alpha = b[6],
            Gap = b[7], Length = b[8],
            Thickness = (b[10] | b[11] << 8 | b[12] << 16 | b[13] << 24) >> 23 & 0x1f,
            OutlineMode = b[1] == 3 ? b[2] >> 5 & 1 : Math.Min(b[13] >> 4 & 3, 2),
            OutlineAlpha = 255,
        },
        _ => throw new FormatException("Unknown CS2 crosshair version."),
    };

    /// <summary>The first format stores a color preset; only preset 5 reads the RGB values.</summary>
    private static Cs2Crosshair WithPreset(this Cs2Crosshair c, int preset) => preset switch
    {
        0 => c with { Red = 250, Green = 50, Blue = 50 },
        1 => c with { Red = 50, Green = 250, Blue = 50 },
        2 => c with { Red = 250, Green = 250, Blue = 50 },
        3 => c with { Red = 50, Green = 50, Blue = 250 },
        4 => c with { Red = 50, Green = 250, Blue = 250 },
        _ => c,
    };

    private static void ConvertCs2(Cs2Crosshair c, Builder b)
    {
        // The first format only has styles 0-5, all of them crosses.
        int style = c.Legacy ? (c.Style is 4 ? 4 : 2) : c.Style;
        double factor = b.ScreenHeight / (double)Math.Max(c.ScreenHeight, 1);
        double gap = c.Gap, length = c.Length, thickness = c.Thickness;
        if (c.Legacy)
        {
            gap += 4;
            b.Note("GameCode_Note_Units");
        }
        else if (c.ScreenHeight != b.ScreenHeight) b.Note("GameCode_Note_Scaled", c.ScreenHeight.ToString(CultureInfo.InvariantCulture));
        if (gap < 0) b.Note("GameCode_Note_NegativeGap");
        int pixelGap = b.Fit(Math.Max(0, gap) * factor, 0, 128);
        int pixelThickness = b.Fit(thickness * factor, 1, 64);
        double pixelLength = length * factor;
        string color = Hex(c.Red, c.Green, c.Blue);
        double opacity = c.Alpha / 255.0;
        if (c.FollowRecoil) b.Note("GameCode_Note_Recoil");

        CrosshairLayer Layer(LayerKind kind) => new()
        {
            Kind = kind,
            Color = color,
            Opacity = opacity,
            Outline = c.OutlineMode > 0 && c.OutlineAlpha > 0,
            OutlineColor = Hex(c.OutlineRed, c.OutlineGreen, c.OutlineBlue),
            OutlineThickness = 1,
        };
        if (c.OutlineMode == 2) b.Note("GameCode_Note_HalfOutline");
        if (c.OutlineMode > 0 && c.OutlineAlpha is > 0 and < 255) b.Note("GameCode_Note_OutlineOpacity");

        bool dot = c.Dot || style == 6;
        if (style is 1 or 3 or 8)
        {
            var shape = Layer(style == 8 ? LayerKind.Box : LayerKind.Ring);
            shape.Length = b.Fit(2.0 * (pixelGap + pixelThickness), 1, 256);
            shape.Thickness = pixelThickness;
            shape.Gap = 0;
            b.Add(shape);
            b.Note("GameCode_Note_Shape");
        }
        else if (style != 6 && pixelLength > 0)
        {
            var arms = Layer(LayerKind.Arms);
            arms.Length = b.Fit(pixelLength, 1, 256);
            arms.Thickness = pixelThickness;
            arms.Gap = pixelGap;
            arms.Arms = c.TStyle ? ArmMask.All & ~ArmMask.Top : ArmMask.All;
            b.Add(arms);
            if (style is 7 or 9) b.Note("GameCode_Note_Shape");
        }
        if (style is 0 or 1 or 2 or 5 or 7) b.Note("GameCode_Note_Movement");
        if (dot)
        {
            // A box as thick as it is long is the game's square dot.
            var square = Layer(LayerKind.Box);
            square.Length = square.Thickness = pixelThickness;
            square.Gap = 0;
            b.Add(square);
        }
    }

    // ---- Valorant ----
    // No official format description exists. Keys follow community tools (see docs/GAME_CODES.md);
    // only the primary crosshair is converted, and everything else is reported.

    private static readonly string[] Colors = ["#FFFFFF", "#00FF00", "#7FFF00", "#DFFF00", "#FFFF00", "#00FFFF", "#FF00FF", "#FF0000"];

    private static void ConvertValorant(string text, Builder b)
    {
        var tokens = text.TrimEnd(';').Split(';');
        var general = new Dictionary<string, string>(StringComparer.Ordinal);
        var primary = new Dictionary<string, string>(StringComparer.Ordinal);
        var current = general;
        for (int i = 1; i < tokens.Length; i++)
        {
            switch (tokens[i])
            {
                case "P": current = primary; continue;
                case "A": current = []; b.Note("GameCode_Note_Ads"); continue;
                case "S": current = []; b.Note("GameCode_Note_Sniper"); continue;
            }
            if (tokens[i].Length is 0 or > 3 || i + 1 >= tokens.Length) throw new FormatException("Truncated Valorant code.");
            current[tokens[i]] = tokens[++i];
        }

        double Number(string key, double fallback)
        {
            if (!primary.TryGetValue(key, out var value)) return fallback;
            return double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) && double.IsFinite(number)
                ? Math.Clamp(number, -10000, 10000) : throw new FormatException("Invalid Valorant value.");
        }

        var known = new HashSet<string>(["c", "u", "b", "h", "t", "o", "d", "z", "a", "f", "s", "m"]);
        foreach (var prefix in new[] { "0", "1" })
            foreach (var key in new[] { "b", "t", "l", "v", "g", "o", "a", "m", "s", "f", "e" }) known.Add(prefix + key);
        var unknown = primary.Keys.Where(key => !known.Contains(key)).ToList();
        if (unknown.Count > 0) b.Note("GameCode_Note_Unknown", string.Join(", ", unknown));

        int index = (int)Number("c", 0);
        string color = index >= 0 && index < Colors.Length ? Colors[index] : Colors[0];
        if (index == 8 && primary.TryGetValue("u", out var custom))
        {
            if (custom.Length is not (6 or 8) || !custom.All(char.IsAsciiHexDigit)) throw new FormatException("Invalid Valorant color.");
            color = "#" + custom[..6].ToUpperInvariant();
        }
        bool outline = Number("h", 1) != 0 && Number("o", .5) > 0;
        int outlineThickness = b.Fit(Number("t", 1), 1, 8);
        if (outline && Number("o", .5) < 1) b.Note("GameCode_Note_OutlineOpacity");

        CrosshairLayer Layer(LayerKind kind, double opacity) => new()
        {
            Kind = kind,
            Color = color,
            Opacity = Math.Clamp(opacity, 0, 1),
            Outline = outline,
            OutlineThickness = outlineThickness,
            OutlineColor = "#000000",
        };

        // Outer lines first, so the inner lines and the dot are drawn over them.
        foreach (var (prefix, thickness, length, offset, opacity) in new[] { ("1", 2.0, 2.0, 10.0, .35), ("0", 2.0, 6.0, 3.0, .8) })
        {
            if (Number(prefix + "b", 1) == 0) continue;
            int t = (int)Math.Round(Number(prefix + "t", thickness));
            double horizontal = Number(prefix + "l", length);
            double vertical = Number(prefix + "g", 0) != 0 ? Number(prefix + "v", horizontal) : horizontal;
            double alpha = Number(prefix + "a", opacity);
            if (t <= 0 || alpha <= 0 || (horizontal <= 0 && vertical <= 0)) continue;
            if (Number(prefix + "m", prefix == "0" ? 0 : 1) != 0 || Number(prefix + "f", 1) != 0) b.Note("GameCode_Note_Movement");

            void Lines(ArmMask mask, double size)
            {
                if (size <= 0) return;
                var arms = Layer(LayerKind.Arms, alpha);
                arms.Arms = mask;
                arms.Length = b.Fit(size, 1, 256);
                arms.Thickness = b.Fit(t, 1, 64);
                arms.Gap = b.Fit(Math.Max(0, Number(prefix + "o", offset)), 0, 128);
                b.Add(arms);
            }
            if (horizontal == vertical) Lines(ArmMask.All, horizontal);
            else
            {
                Lines(ArmMask.Left | ArmMask.Right, horizontal);
                Lines(ArmMask.Top | ArmMask.Bottom, vertical);
            }
        }
        if (Number("d", 0) != 0)
        {
            var dot = Layer(LayerKind.Box, Number("a", 1));
            dot.Length = dot.Thickness = b.Fit(Number("z", 2), 1, 64);
            dot.Gap = 0;
            b.Add(dot);
        }
    }

    private static string Hex(int red, int green, int blue) => $"#{red:X2}{green:X2}{blue:X2}";
}
