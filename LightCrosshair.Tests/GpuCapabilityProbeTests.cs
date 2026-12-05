using LightCrosshair.Contracts;
using LightCrosshair.GpuDriver;
using Xunit;

namespace LightCrosshair.Tests;

public class GpuCapabilityProbeTests
{
    [Fact]
    public void NvidiaVendorAloneOffersNothingUntilTheProbeAnswers()
    {
        var gpu = GpuCapabilityProbe.Initial(GpuVendorKind.Nvidia);

        Assert.False(gpu.NvidiaDigitalVibrance);
        Assert.False(gpu.NvidiaFpsCap);
        Assert.Equal(GpuCapabilityReasons.Checking, gpu.NvidiaDigitalVibranceReason);
        Assert.Equal(GpuCapabilityReasons.Checking, gpu.NvidiaFpsCapReason);
        Assert.True(gpu.SoftwareGamma);
    }

    [Fact]
    public void EachFeatureFollowsItsOwnProbe()
    {
        var gpu = GpuCapabilityProbe.FromProbe(GpuVendorKind.Nvidia, new NvidiaHelperResponse
        {
            Success = true,
            FpsCapStatus = GpuCapabilityStatus.Supported,
            VibranceStatus = GpuCapabilityStatus.Unavailable,
        });

        Assert.True(gpu.NvidiaFpsCap);
        Assert.Null(gpu.NvidiaFpsCapReason);
        Assert.False(gpu.NvidiaDigitalVibrance);
        Assert.Equal(GpuCapabilityReasons.ProbeFailed, gpu.NvidiaDigitalVibranceReason);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void HelperFailureOrMissingStatusesMeansDriverApiUnavailable(bool success)
    {
        var response = success ? new NvidiaHelperResponse { Success = true } : NvidiaHelperResponse.Error("NVAPI failed");

        foreach (var gpu in new[] { GpuCapabilityProbe.FromProbe(GpuVendorKind.Nvidia, response), GpuCapabilityProbe.FromProbe(GpuVendorKind.Nvidia, null) })
        {
            Assert.False(gpu.NvidiaDigitalVibrance);
            Assert.False(gpu.NvidiaFpsCap);
            Assert.Equal(GpuCapabilityReasons.DriverApi, gpu.NvidiaDigitalVibranceReason);
            Assert.Equal(GpuCapabilityReasons.DriverApi, gpu.NvidiaFpsCapReason);
        }
    }

    [Theory]
    [InlineData(GpuVendorKind.Amd, true)]
    [InlineData(GpuVendorKind.Intel, false)]
    [InlineData(GpuVendorKind.Unknown, false)]
    public void OtherVendorsAreNeverOfferedNvidiaFeaturesEvenWithASupportedProbe(GpuVendorKind vendor, bool amdColor)
    {
        var gpu = GpuCapabilityProbe.FromProbe(vendor, new NvidiaHelperResponse
        {
            Success = true,
            FpsCapStatus = GpuCapabilityStatus.Supported,
            VibranceStatus = GpuCapabilityStatus.Supported,
        });

        Assert.False(gpu.NvidiaDigitalVibrance);
        Assert.False(gpu.NvidiaFpsCap);
        Assert.Equal(GpuCapabilityReasons.NotNvidia, gpu.NvidiaFpsCapReason);
        Assert.Equal(amdColor, gpu.AmdColor);
    }

    [Theory]
    [InlineData(new uint[] { 0x10835002u, 0x10834FEEu }, 0x10835002u)]
    [InlineData(new uint[] { 0x10834FEEu }, 0x10834FEEu)]
    public void FrameRateLimiterPrefersTheSettingTheDriverListsNewestFirst(uint[] available, uint expected) =>
        Assert.Equal(expected, NvidiaProfileSettingCatalog.PickFrameRateLimiter(available));

    [Fact]
    public void NoListedLimiterMeansNoFpsCap() =>
        Assert.Null(NvidiaProfileSettingCatalog.PickFrameRateLimiter(new uint[] { 0x10835000u, 0x007BA09Eu }));

    [Fact]
    public void ProbeRequestPassesValidationWithoutATarget() =>
        Assert.Null(NvidiaHelperRequestValidator.ValidateBeforeDriver(NvidiaHelperRequest.ProbeCapabilities()));
}
