#nullable enable

using LightCrosshair.Contracts;

namespace LightCrosshair.GpuDriver
{
    /// <summary>
    /// Turns the vendor and the helper's per-feature driver probes into the runtime capabilities the UI sees.
    /// A feature is offered only when its own probe succeeded, never because the GPU is an NVIDIA one.
    /// </summary>
    internal static class GpuCapabilityProbe
    {
        public static Contracts.GpuCapabilities Initial(GpuVendorKind vendor) => new()
        {
            SoftwareGamma = true,
            AmdColor = vendor == GpuVendorKind.Amd,
            NvidiaDigitalVibranceReason = vendor == GpuVendorKind.Nvidia ? GpuCapabilityReasons.Checking : GpuCapabilityReasons.NotNvidia,
            NvidiaFpsCapReason = vendor == GpuVendorKind.Nvidia ? GpuCapabilityReasons.Checking : GpuCapabilityReasons.NotNvidia
        };

        public static Contracts.GpuCapabilities FromProbe(GpuVendorKind vendor, NvidiaHelperResponse? response)
        {
            var result = Initial(vendor);
            if (vendor != GpuVendorKind.Nvidia) return result;

            // No statuses means the helper could not start NVAPI (or did not run at all).
            bool apiAvailable = response is { Success: true, FpsCapStatus: not null, VibranceStatus: not null };
            result.NvidiaDigitalVibrance = apiAvailable && response!.VibranceStatus == GpuCapabilityStatus.Supported;
            result.NvidiaFpsCap = apiAvailable && response!.FpsCapStatus == GpuCapabilityStatus.Supported;
            result.NvidiaDigitalVibranceReason = result.NvidiaDigitalVibrance ? null : apiAvailable ? GpuCapabilityReasons.ProbeFailed : GpuCapabilityReasons.DriverApi;
            result.NvidiaFpsCapReason = result.NvidiaFpsCap ? null : apiAvailable ? GpuCapabilityReasons.ProbeFailed : GpuCapabilityReasons.DriverApi;
            return result;
        }
    }
}
