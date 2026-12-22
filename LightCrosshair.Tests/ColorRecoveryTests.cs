using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using LightCrosshair.Core;
using LightCrosshair.Contracts;
using LightCrosshair.GpuDriver;
using Xunit;

namespace LightCrosshair.Tests;

public sealed class ColorRecoveryTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "lc2-colors-" + Guid.NewGuid().ToString("N"));
    public void Dispose() { if (Directory.Exists(_directory)) Directory.Delete(_directory, true); }
    [Fact]
    public async Task RefusedDriverApplyReportsUnsupportedOnceAndRollbackKeepsTheErrorUntilSuccessOrLeave()
    {
        var fake = new FakeColors { ApplySucceeds = false, ApplyError = "ADL_Display_Color_Set returned -3 (not supported)" };
        var session = new ColorSession(_directory, () => fake);
        var statuses = new System.Collections.Generic.List<string?>();
        session.StatusChanged += (_, code) => statuses.Add(code);
        await session.SetAsync(new() { Gamma = 115 });
        Assert.Equal(new[] { "unsupported" }, statuses);
        Assert.Equal(1, fake.Restores);
        Assert.False(File.Exists(Path.Combine(_directory, "colors-applied.json")));
        await session.SetAsync(new() { Gamma = 115 });
        string log = File.ReadAllText(Path.Combine(_directory, "logs", "core.log"));
        Assert.Contains(fake.ApplyError, log);
        Assert.Single(log.Split('\n'), line => line.Contains("Display color transaction"));
        Assert.Equal("unsupported", statuses.Last());
        fake.ApplySucceeds = true;
        await session.SetAsync(new()); Assert.Null(statuses.Last());
        fake.ApplySucceeds = false;
        await session.SetAsync(new()); Assert.Equal("unsupported", statuses.Last());
        await session.SetAsync(null); Assert.Null(statuses.Last());
    }
    [Fact]
    public async Task ObsoleteHardwareCompletionCannotPublishAnErrorIntoTheNextContext()
    {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var fake = new FakeColors { ApplySucceeds = false, BeforeApply = () => { entered.SetResult(); release.Task.GetAwaiter().GetResult(); } };
        var session = new ColorSession(_directory, () => fake);
        var statuses = new System.Collections.Generic.List<string?>();
        session.StatusChanged += (_, code) => statuses.Add(code);
        Task apply = session.SetAsync(new()); await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Task leave = session.SetAsync(null); release.SetResult(); await Task.WhenAll(apply, leave);
        Assert.Single(statuses); Assert.Null(statuses[0]);
    }
    [Fact]
    public async Task RestoreFailurePreservesItsPhaseAndVendorMessage()
    {
        var fake = new FakeColors(); var session = new ColorSession(_directory, () => fake);
        string? status = null; session.StatusChanged += (_, code) => status = code;
        await session.SetAsync(new()); fake.RestoreSucceeds = false;
        await session.SetAsync(null);
        Assert.Equal("restore_failed", status);
        Assert.Contains("ADL restore returned -3", File.ReadAllText(Path.Combine(_directory, "logs", "core.log")));
        Assert.True(File.Exists(Path.Combine(_directory, "colors-applied.json")));
        fake.RestoreSucceeds = true; await session.SetAsync(null); Assert.Null(status);
    }
    [Fact]
    public void LifecycleLogRetainsTheOperationMessage()
    {
        Program.LogLifecycle("ADL baseline captured for 12 channels.", "AmdAdlColorManager");
        string log = File.ReadAllText(Path.Combine(Program.DataRoot, "logs", "core.log"));
        Assert.Contains("AmdAdlColorManager: ADL baseline captured for 12 channels.", log);
    }
    [Fact]
    public async Task BaselineIsDurableBeforeApplyAndNextProcessRestoresIt()
    {
        string marker = Path.Combine(_directory, "colors-applied.json");
        var first = new FakeColors { BeforeApply = () => Assert.True(File.Exists(marker)) };
        await new ColorSession(_directory, () => first).SetAsync(new() { Gamma = 120 });
        Assert.True(File.Exists(marker)); Assert.Equal(1, first.Applies);
        var afterCrash = new FakeColors();
        await new ColorSession(_directory, () => afterCrash).RecoverAsync();
        Assert.Equal(1, afterCrash.Restores); Assert.NotNull(afterCrash.Loaded?.Global);
        Assert.False(File.Exists(marker));
    }
    [Fact]
    public async Task FailedRestorationKeepsMarkerAndBlocksAnotherApply()
    {
        var fake = new FakeColors(); var session = new ColorSession(_directory, () => fake);
        await session.SetAsync(new()); fake.RestoreSucceeds = false;
        await session.SetAsync(null);
        await session.SetAsync(new() { Gamma = 140 });
        Assert.Equal(1, fake.Applies); Assert.True(File.Exists(Path.Combine(_directory, "colors-applied.json")));
        fake.RestoreSucceeds = true; await session.SetAsync(null);
        Assert.False(File.Exists(Path.Combine(_directory, "colors-applied.json")));
    }
    [Fact]
    public async Task VibranceRecoveryKeepsExactDriverUnitsInsteadOfRoundingToPercent()
    {
        var baseline = new NvidiaVibranceState("display", 543);
        NvidiaVibranceState? restored = null;
        NvidiaHelperResponse Helper(NvidiaHelperRequest request)
        {
            if (request.Operation == NvidiaHelperOperations.GetVibrance) return new() { Success = true, VibranceState = baseline };
            if (request.Operation == NvidiaHelperOperations.RestoreVibrance) restored = request.VibranceState;
            return new() { Success = true };
        }
        await new ColorSession(_directory, () => new FakeColors(), Helper).SetAsync(new() { NvidiaDigitalVibrance = 75 });
        await new ColorSession(_directory, () => new FakeColors(), Helper).RecoverAsync();
        Assert.Equal(baseline, restored);
        Assert.False(File.Exists(Path.Combine(_directory, "colors-applied.json")));
    }
    [Fact]
    public async Task LeavingAGameDiscardsQueuedStaleAppliesBehindASlowDriverCall()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var fake = new FakeColors { BeforeApply = () => { started.TrySetResult(); release.Task.GetAwaiter().GetResult(); } };
        var session = new ColorSession(_directory, () => fake);
        Task first = session.SetAsync(new() { Gamma = 110 });
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Task obsolete = session.SetAsync(new() { Gamma = 120 });
        Task leave = session.SetAsync(null);
        release.SetResult();
        await Task.WhenAll(first, obsolete, leave);
        Assert.Equal(1, fake.Applies); Assert.Equal(1, fake.Restores);
        Assert.False(File.Exists(Path.Combine(_directory, "colors-applied.json")));
    }
    [Fact]
    public async Task LiveChangesWriteOverTheKeptBaselineWithoutRestoringBetweenValues()
    {
        string marker = Path.Combine(_directory, "colors-applied.json");
        var fake = new FakeColors(); int created = 0;
        var session = new ColorSession(_directory, () => { created++; return fake; });
        foreach (int gamma in new[] { 110, 120, 130, 120 }) await session.SetAsync(new() { Gamma = gamma });
        Assert.Equal(4, fake.Applies); Assert.Equal(0, fake.Restores); Assert.Equal(1, created);
        Assert.Equal(130 - 10, fake.Last?.Gamma);
        Assert.True(File.Exists(marker));
        await session.SetAsync(null);
        Assert.Equal(1, fake.Restores); Assert.False(File.Exists(marker));
    }
    [Fact]
    public async Task DroppingNvidiaVibranceRestoresTheBaselineBeforeTheNextValues()
    {
        int vibranceRestores = 0;
        NvidiaHelperResponse Helper(NvidiaHelperRequest request)
        {
            if (request.Operation == NvidiaHelperOperations.GetVibrance) return new() { Success = true, VibranceState = new("display", 512) };
            if (request.Operation == NvidiaHelperOperations.RestoreVibrance) vibranceRestores++;
            return new() { Success = true };
        }
        var fake = new FakeColors(); var session = new ColorSession(_directory, () => fake, Helper);
        await session.SetAsync(new() { NvidiaDigitalVibrance = 70 });
        await session.SetAsync(new() { NvidiaDigitalVibrance = 80 });
        Assert.Equal(0, vibranceRestores);
        await session.SetAsync(new() { Gamma = 110 });
        Assert.Equal(1, vibranceRestores); Assert.Equal(1, fake.Restores);
    }
    [Fact]
    public async Task NeutralVibranceNeverTouchesTheScreenEffect()
    {
        var api = new FakeEffect(); var session = new ColorSession(_directory, () => new FakeColors(), null, api);
        await session.SetAsync(new() { Gamma = 120 }); await session.SetAsync(null); await session.RecoverAsync();
        Assert.Empty(api.Calls);
    }
    [Fact]
    public async Task SaturationFollowsTheJournalAndRampThenUpdatesLiveAndIsRemovedBeforeTheRampRestore()
    {
        string marker = Path.Combine(_directory, "colors-applied.json");
        var api = new FakeEffect(); var fake = new FakeColors { OnRestore = () => api.Calls.Add("ramp restore") };
        fake.BeforeApply = () => { Assert.True(File.Exists(marker)); api.Calls.Add("ramp"); };
        var session = new ColorSession(_directory, () => fake, null, api);
        await session.SetAsync(new() { Vibrance = 80 }); await session.SetAsync(new() { Vibrance = 90 });
        Assert.Equal(DesktopSaturation.Matrix(90), api.Effect);
        await session.SetAsync(null);
        Assert.Equal(new[] { "ramp", "start", "set", "ramp", "set", "set", "stop", "ramp restore" }, api.Calls);
        Assert.Equal(DesktopSaturation.Matrix(50), api.Effect); Assert.Single(api.Threads.Distinct());
        Assert.False(File.Exists(marker));
    }
    [Fact]
    public async Task RefusedSaturationRollsTheRampBackAndReportsUnsupported()
    {
        var api = new FakeEffect { SetSucceeds = false }; var fake = new FakeColors();
        var session = new ColorSession(_directory, () => fake, null, api);
        string? status = null; session.StatusChanged += (_, code) => status = code;
        await session.SetAsync(new() { Vibrance = 80 });
        Assert.Equal("unsupported", status); Assert.Equal(1, fake.Restores); Assert.Equal("stop", api.Calls.Last());
        Assert.False(File.Exists(Path.Combine(_directory, "colors-applied.json")));
    }
    [Fact]
    public async Task FailedSaturationRemovalKeepsTheJournalUntilItSucceeds()
    {
        string marker = Path.Combine(_directory, "colors-applied.json");
        var api = new FakeEffect(); var session = new ColorSession(_directory, () => new FakeColors(), null, api);
        string? status = null; session.StatusChanged += (_, code) => status = code;
        await session.SetAsync(new() { Vibrance = 80 }); api.SetSucceeds = false;
        await session.SetAsync(null); Assert.Equal("restore_failed", status); Assert.True(File.Exists(marker));
        api.SetSucceeds = true;
        await session.SetAsync(null); Assert.Null(status); Assert.False(File.Exists(marker));
        Assert.Equal(DesktopSaturation.Matrix(50), api.Effect);
    }
    [Fact]
    public async Task SomebodyElsesEffectIsNeitherOverwrittenNorRemoved()
    {
        var foreign = DesktopSaturation.Matrix(0);
        var api = new FakeEffect { Effect = foreign }; var session = new ColorSession(_directory, () => new FakeColors(), null, api);
        string? status = null; session.StatusChanged += (_, code) => status = code;
        await session.SetAsync(new() { Vibrance = 80 });
        Assert.Equal("unsupported", status); Assert.Same(foreign, api.Effect); Assert.DoesNotContain("set", api.Calls);
        api.Effect = DesktopSaturation.Matrix(50);
        await session.SetAsync(new() { Vibrance = 80 }); api.Effect = foreign;
        await session.SetAsync(null);
        Assert.Null(status); Assert.Same(foreign, api.Effect);
    }
    [Theory]
    [InlineData(true, null, false)] [InlineData(false, 75, false)] [InlineData(false, 50, true)] [InlineData(false, null, true)]
    public async Task DriverSaturationIsNeverDoubled(bool amdDriver, int? nvidia, bool software)
    {
        var api = new FakeEffect(); var state = new NvidiaVibranceState("display", 512);
        var session = new ColorSession(_directory, () => new FakeColors { DriverSaturation = amdDriver }, _ => new() { Success = true, VibranceState = state }, api);
        await session.SetAsync(new() { Vibrance = 80, NvidiaDigitalVibrance = nvidia });
        Assert.Equal(software, api.Calls.Contains("set"));
        await session.SetAsync(null);
    }
    [Fact]
    public void AmdDriverIsUsedForSaturationOnlyWhenItCoversEveryDisplay()
    {
        const int saturation = 1 << 2, contrast = 1 << 1;
        AmdChannelSnapshot Channel(int display, int type) => new(0, display, type, 100);
        Assert.False(AmdAdlColorManager.SaturatesEveryDisplay([], 1));
        Assert.True(AmdAdlColorManager.SaturatesEveryDisplay([Channel(0, saturation), Channel(1, saturation)], 2));
        Assert.False(AmdAdlColorManager.SaturatesEveryDisplay([Channel(0, saturation), Channel(1, contrast)], 2));
        Assert.False(AmdAdlColorManager.SaturatesEveryDisplay([Channel(0, saturation)], 2));
    }
    [Fact]
    public void SaturationMatrixIsIdentityAtNeutralGrayscaleAtZeroAndKeepsGrays()
    {
        static float[] Map(int vibrance, float r, float g, float b)
        {
            var m = DesktopSaturation.Matrix(vibrance);
            return Enumerable.Range(0, 3).Select(c => r * m[c] + g * m[5 + c] + b * m[10 + c]).ToArray();
        }
        Assert.Equal(Enumerable.Range(0, 25).Select(i => i % 6 == 0 ? 1f : 0f), DesktopSaturation.Matrix(50));
        var gray = Map(0, .8f, .4f, .2f);
        Assert.Equal(gray[0], gray[1], 5); Assert.Equal(gray[1], gray[2], 5);
        foreach (int vibrance in new[] { 0, 25, 75, 100 })
            foreach (float channel in Map(vibrance, .5f, .5f, .5f)) Assert.Equal(.5f, channel, 5);
        var boosted = Map(80, .6f, .4f, .4f);
        Assert.True(boosted[0] - boosted[1] > .2f);
    }
    [Fact]
    public async Task ZoomSharesOneSessionWithColorsAndEachRestoresAlone()
    {
        var api = new FakeEffect(); var session = new ColorSession(_directory, () => new FakeColors(), null, api);
        Assert.Null(await session.ZoomAsync(null)); Assert.Empty(api.Calls);
        await session.SetAsync(new() { Vibrance = 80 });
        Assert.Null(await session.ZoomAsync(new(2, 640, 360, true)));
        Assert.Equal((2f, 640, 360), api.Zoom); Assert.True(api.Smoothed);
        await session.SetAsync(null);
        Assert.Equal((2f, 640, 360), api.Zoom); Assert.DoesNotContain("stop", api.Calls);
        Assert.Null(await session.ZoomAsync(new(3, 853, 480, false))); Assert.False(api.Smoothed);
        Assert.Null(await session.ZoomAsync(null));
        Assert.Equal((1f, 0, 0), api.Zoom);
        Assert.Single(api.Calls, "start"); Assert.Single(api.Calls, "stop"); Assert.Equal("stop", api.Calls.Last());
        Assert.Single(api.Threads.Distinct());
        // The session starts again after it was closed.
        Assert.Null(await session.ZoomAsync(new(2, 640, 360, false))); Assert.Null(await session.ZoomAsync(null)); Assert.Equal((1f, 0, 0), api.Zoom);
    }
    [Fact]
    public async Task AnotherMagnifierIsNeitherReplacedNorResetAndARefusedZoomClosesTheSession()
    {
        var api = new FakeEffect { Zoom = (3, 10, 20) }; var session = new ColorSession(_directory, () => new FakeColors(), null, api);
        Assert.NotNull(await session.ZoomAsync(new(2, 640, 360, false)));
        Assert.Equal((3f, 10, 20), api.Zoom); Assert.Equal("stop", api.Calls.Last());
        api.Zoom = (1, 0, 0); Assert.Null(await session.ZoomAsync(new(2, 640, 360, false)));
        api.Zoom = (3, 10, 20); Assert.Null(await session.ZoomAsync(null)); Assert.Equal((3f, 10, 20), api.Zoom);
        api.Zoom = (1, 0, 0); api.ZoomSucceeds = false;
        Assert.NotNull(await session.ZoomAsync(new(2, 640, 360, true)));
        Assert.False(api.Smoothed); Assert.Equal("stop", api.Calls.Last());
    }
    [Fact]
    public async Task AFailedZoomRemovalIsReportedAndCanBeRetried()
    {
        var api = new FakeEffect(); var session = new ColorSession(_directory, () => new FakeColors(), null, api);
        await session.ZoomAsync(new(2, 640, 360, false)); api.ZoomSucceeds = false;
        Assert.NotNull(await session.ZoomAsync(null));
        api.ZoomSucceeds = true;
        Assert.Null(await session.ZoomAsync(null)); Assert.Equal((1f, 0, 0), api.Zoom);
    }
    [Fact]
    public void ZoomKeepsTheCenterOfTheChosenMonitorInPlace()
    {
        foreach (var monitor in new System.Drawing.Rectangle[] { new(0, 0, 2560, 1440), new(-1080, -704, 1080, 1920) })
            foreach (double level in new[] { 1.5, 2, 4 })
            {
                var zoom = DesktopZoom.Around(monitor, level, false);
                Assert.InRange((monitor.X + monitor.Width / 2.0 - zoom.X) * level, monitor.X + monitor.Width / 2.0 - level, monitor.X + monitor.Width / 2.0 + level);
                Assert.InRange((monitor.Y + monitor.Height / 2.0 - zoom.Y) * level, monitor.Y + monitor.Height / 2.0 - level, monitor.Y + monitor.Height / 2.0 + level);
            }
    }
    [Fact]
    public async Task DarkBoostComposesWithTheActiveColorsAndTurningItOffReturnsToThem()
    {
        var api = new FakeEffect(); var fake = new FakeColors(); var session = new ColorSession(_directory, () => fake, null, api);
        var colors = new DisplayColorSettings { Gamma = 110, Contrast = 105, Vibrance = 80 };
        await session.SetAsync(colors); var before = fake.Last;
        var (boosted, tint) = DarkBoost.Apply(colors, new() { Strength = 60 });
        await session.SetAsync(boosted, tint);
        Assert.Equal(80, boosted.Gamma); Assert.Equal(105, boosted.Contrast); Assert.NotEqual(before, fake.Last);
        Assert.Equal(DesktopSaturation.Matrix(80), api.Effect); // neutral tint keeps Vibrance
        (boosted, tint) = DarkBoost.Apply(colors, new() { Strength = 60, Tint = DarkBoostTint.Green });
        await session.SetAsync(boosted, tint);
        Assert.Equal(DesktopSaturation.Matrix(DarkBoostTint.Green), api.Effect);
        Assert.Equal((110, 80), (colors.Gamma, colors.Vibrance));
        await session.SetAsync(colors);
        Assert.Equal(before, fake.Last); Assert.Equal(DesktopSaturation.Matrix(80), api.Effect);
        await session.SetAsync(null);
        Assert.Equal(DesktopSaturation.Matrix(50), api.Effect); Assert.False(File.Exists(Path.Combine(_directory, "colors-applied.json")));
        Assert.Equal(50, DarkBoost.Apply(new() { Gamma = 60 }, new() { Strength = 100 }).Colors.Gamma);
        Assert.Null(DarkBoost.Apply(null, new() { Tint = DarkBoostTint.Amber }).Colors.NvidiaDigitalVibrance);
    }
    [Fact]
    public async Task ARefusedTintRollsTheGammaBack()
    {
        var api = new FakeEffect { SetSucceeds = false }; var fake = new FakeColors(); var session = new ColorSession(_directory, () => fake, null, api);
        var (boosted, tint) = DarkBoost.Apply(null, new() { Tint = DarkBoostTint.Cyan });
        await session.SetAsync(boosted, tint);
        Assert.Equal(1, fake.Restores); Assert.False(File.Exists(Path.Combine(_directory, "colors-applied.json")));
    }
    private sealed class FakeEffect : DesktopSaturation.IApi
    {
        public System.Collections.Generic.List<string> Calls = new(); public System.Collections.Generic.List<int> Threads = new();
        public float[] Effect = DesktopSaturation.Matrix(50); public bool SetSucceeds = true;
        private void Call(string name) { Calls.Add(name); Threads.Add(Environment.CurrentManagedThreadId); }
        public string? Start() { Call("start"); return null; }
        public float[]? Get() => Effect;
        public bool Set(float[] effect) { Call("set"); if (SetSucceeds) Effect = effect; return SetSucceeds; }
        public (float Level, int X, int Y) Zoom = (1, 0, 0); public bool ZoomSucceeds = true; public bool Smoothed;
        public (float Level, int X, int Y)? GetZoom() => Zoom;
        public bool SetZoom(float level, int x, int y) { Call("zoom"); if (ZoomSucceeds) Zoom = (level, x, y); return ZoomSucceeds; }
        public void Smooth(bool on) => Smoothed = on;
        public void Stop() => Call("stop");
    }
    private sealed class FakeColors : IGpuColorManager
    {
        public bool DriverSaturation { get; init; } public Action? OnRestore;
        public string BackendName => "Fake"; public GpuVendor Vendor => GpuVendor.Unknown;
        public string AdapterDescription => "Fake"; public bool IsVendorDriverPath => false; public string StatusMessage => "";
        public Action? BeforeApply; public bool RestoreSucceeds = true, ApplySucceeds = true; public string? ApplyError; public int Applies, Restores;
        public ColorRecoverySnapshot? Loaded;
        public bool TryCaptureOriginalState(out string? error) { error = null; return true; }
        public ColorAdjustment? Last;
        public bool TryApply(ColorAdjustment adjustment, out string? error) { ColorWriteGuard.BeforeWrite?.Invoke(); BeforeApply?.Invoke(); Applies++; Last = adjustment; error = ApplyError; return ApplySucceeds; }
        public bool TryRestore(out string? error) { OnRestore?.Invoke(); Restores++; error = RestoreSucceeds ? null : "ADL restore returned -3"; return RestoreSucceeds; }
        public ColorRecoverySnapshot CaptureRecovery() => new() { Global = new() { Red = new ushort[256], Green = new ushort[256], Blue = new ushort[256] } };
        public void LoadRecovery(ColorRecoverySnapshot snapshot) => Loaded = snapshot;
    }
}
