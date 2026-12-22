using LightCrosshair.Contracts;

namespace LightCrosshair.Core;

internal static class DarkBoost
{
    /// <summary>The colors in effect, with dark areas lifted. The input is never changed, so turning the boost off is just applying it again.</summary>
    internal static (DisplayColorSettings Colors, DarkBoostTint Tint) Apply(DisplayColorSettings? colors, DarkBoostSettings boost)
    {
        var result = colors is null ? new() : Validation.Copy(colors);
        // A lower gamma value lifts shadows and keeps black and white. 50 is the ramp's floor: a very low base has less room left.
        result.Gamma = Math.Max(50, result.Gamma - boost.Strength / 2);
        if (boost.Tint != DarkBoostTint.Neutral)
        {
            // One tint replaces saturation. The NVIDIA value stays set so the color session keeps its baseline.
            result.Vibrance = DesktopSaturation.Neutral;
            if (result.NvidiaDigitalVibrance.HasValue) result.NvidiaDigitalVibrance = DesktopSaturation.Neutral;
        }
        return (result, boost.Tint);
    }
}
