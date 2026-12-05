using LightCrosshair.Contracts;
using LightCrosshair.UI.Localization;

namespace LightCrosshair.UI.Services;

/// <summary>Explains why an NVIDIA driver feature is off, from the reason code the Core's probe reported.</summary>
public static class GpuCapabilityText
{
    public static string For(bool supported, string? reason, string probeFailedKey) => supported ? "" : reason switch
    {
        GpuCapabilityReasons.Checking => Loc.Instance["Gpu_ReasonChecking"],
        GpuCapabilityReasons.NotNvidia => Loc.Instance["Gpu_ReasonNotNvidia"],
        GpuCapabilityReasons.DriverApi => Loc.Instance["Gpu_ReasonDriverApi"],
        _ => Loc.Instance[probeFailedKey],
    };
}
