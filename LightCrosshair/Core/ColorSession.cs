using System.Text.Json;
using LightCrosshair.Contracts;
using LightCrosshair.GpuDriver;

namespace LightCrosshair
{

public sealed class RampSnapshot
{
    public ushort[] Red { get; set; } = [];
    public ushort[] Green { get; set; } = [];
    public ushort[] Blue { get; set; } = [];
    internal static RampSnapshot From(Win32GammaColorManager.GammaRamp ramp) => new() { Red = ramp.Red, Green = ramp.Green, Blue = ramp.Blue };
    internal Win32GammaColorManager.GammaRamp ToRamp()
    {
        if (Red?.Length != 256 || Green?.Length != 256 || Blue?.Length != 256) throw new InvalidDataException("Invalid recovery ramp");
        return new() { Red = Red, Green = Green, Blue = Blue };
    }
}
public sealed record AmdChannelSnapshot(int Adapter, int Display, int Type, int Value);
public sealed class ColorRecoverySnapshot
{
    public string Vendor { get; set; } = "";
    public RampSnapshot? Global { get; set; }
    public Dictionary<string, RampSnapshot> Displays { get; set; } = new();
    public List<AmdChannelSnapshot> AmdChannels { get; set; } = [];
    public int? NvidiaVibrance { get; set; }
    public NvidiaVibranceState? NvidiaVibranceState { get; set; }
}

namespace Core
{
    internal static class ColorWriteGuard
    {
        [ThreadStatic] internal static Action? BeforeWrite;
    }
    // The durable marker IS the original state. It is flushed before the first write,
    // survives a killed process, and is removed only when every restoration succeeds.
    internal sealed class ColorSession(string directory, Func<IGpuColorManager>? create = null, Func<NvidiaHelperRequest, NvidiaHelperResponse>? helper = null, DesktopSaturation.IApi? magnification = null)
    {
        public event Action<long, string?>? StatusChanged;
        internal long Revision => Volatile.Read(ref _revision);
        private Task _tail = Task.CompletedTask;
        private long _revision;
        private readonly object _gate = new();
        private IGpuColorManager? _manager;
        private ColorRecoverySnapshot? _original;
        private DisplayColorSettings? _applied;
        private string? _lastFailure;
        private sealed class BackendFailure(string code, string message) : Exception(message) { internal string Code { get; } = code; }
        private readonly Func<IGpuColorManager> _create = create ?? GpuColorManagerFactory.CreateDefault;
        private readonly Func<NvidiaHelperRequest, NvidiaHelperResponse> _helper = helper ?? (request => new NvidiaHelperProcessClient().Run(request));
        private readonly DesktopSaturation _saturation = new(magnification);
        private string Marker => Path.Combine(directory, "colors-applied.json");
        /// <summary>Zoom shares the saturation's Magnification session: Windows allows one per process.</summary>
        internal Task<string?> ZoomAsync(DesktopZoom? zoom) => _saturation.ZoomAsync(zoom);
        public Task SetAsync(DisplayColorSettings? colors, DarkBoostTint tint = DarkBoostTint.Neutral)
        {
            var copy = colors is null ? null : Validation.Copy(colors);
            lock (_gate)
            {
                long revision = ++_revision;
                return _tail = _tail.ContinueWith(_ =>
                {
                    // A slow vendor call must not leave a backlog of obsolete game colors.
                    if (revision == Volatile.Read(ref _revision)) Transition(copy, tint, revision);
                }, CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default);
            }
        }
        public Task RecoverAsync() => SetAsync(null);
        private void Notify(long revision, string? code)
        { if (revision == Revision) StatusChanged?.Invoke(revision, code); }
        private void Transition(DisplayColorSettings? colors, DarkBoostTint tint, long revision, bool rollback = false)
        {
            bool restoring = colors is null;
            try
            {
                // A live session writes new values straight over its kept baseline. Restoring the
                // original first made every preview step flash the old colors.
                bool live = colors is not null && _manager is not null && _original is not null && _applied is not null &&
                    _applied.NvidiaDigitalVibrance.HasValue == colors.NvidiaDigitalVibrance.HasValue && File.Exists(Marker);
                // First, so a ramp or driver problem cannot leave the desktop saturated.
                string? saturationError = live ? null : _saturation.Apply(DesktopSaturation.Neutral);
                if (!live && File.Exists(Marker))
                {
                    _applied = null;
                    restoring = true;
                    _manager ??= _create();
                    _original ??= JsonSerializer.Deserialize<ColorRecoverySnapshot>(File.ReadAllText(Marker), ContractJson.Options) ?? throw new InvalidDataException();
                    if (_original.Vendor != _manager.Vendor.ToString()) throw new InvalidOperationException("Recovery adapter changed");
                    if (_original.Global is null && _original.Displays.Count == 0 && _original.AmdChannels.Count == 0 &&
                        _original.NvidiaVibranceState is null && !_original.NvidiaVibrance.HasValue)
                        throw new InvalidDataException("Color recovery data contains no captured values.");
                    _manager.LoadRecovery(_original);
                    bool gammaOk = _manager.TryRestore(out string? restoreError);
                    bool vibranceOk = _original.NvidiaVibranceState is { } raw
                        ? _helper(new() { Operation = NvidiaHelperOperations.RestoreVibrance, VibranceState = raw }).Success
                        : !_original.NvidiaVibrance.HasValue; // Legacy percentages lack the original display identity.
                    if (!gammaOk || !vibranceOk || saturationError is not null) throw new BackendFailure("restore_failed", $"{_manager.BackendName}: Color restoration failed: {restoreError ?? "gamma restored"}; NVIDIA vibrance restored={vibranceOk}; saturation: {saturationError ?? "restored"}");
                    File.Delete(Marker); _original = null; _manager.Dispose(); _manager = null;
                }
                if (colors is null)
                {
                    if (!rollback) { _lastFailure = null; Notify(revision, null); }
                    return;
                }
                restoring = false;
                string temp = Marker + ".tmp";
                if (!live)
                {
                    _manager?.Dispose();
                    _manager = _create();
                    if (!_manager.TryCaptureOriginalState(out string? captureError)) throw new BackendFailure("unsupported", $"{_manager.BackendName}: Color baseline unavailable: {captureError ?? "driver returned no details"}");
                    _original = _manager.CaptureRecovery(); _original.Vendor = _manager.Vendor.ToString();
                    if (colors.NvidiaDigitalVibrance.HasValue)
                    {
                        var baseline = _helper(new() { Operation = NvidiaHelperOperations.GetVibrance });
                        if (!baseline.Success || baseline.VibranceState is null) throw new BackendFailure("unsupported", "NVIDIA vibrance baseline unavailable");
                        _original.NvidiaVibranceState = baseline.VibranceState;
                    }
                    Directory.CreateDirectory(directory);
                    using (var output = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
                    { JsonSerializer.Serialize(output, _original, ContractJson.Options); output.Flush(true); }
                    File.Move(temp, Marker, true);
                }
                var manager = _manager!;
                ColorWriteGuard.BeforeWrite = () =>
                {
                    // Some legacy backends capture extra endpoints lazily. Refresh the journal
                    // immediately before each hardware write, including those extra baselines.
                    var updated = manager.CaptureRecovery();
                    updated.Vendor = _original!.Vendor; updated.NvidiaVibrance = _original.NvidiaVibrance; updated.NvidiaVibranceState = _original.NvidiaVibranceState;
                    using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
                    { JsonSerializer.Serialize(stream, updated, ContractJson.Options); stream.Flush(true); }
                    File.Move(temp, Marker, true); _original = updated;
                };
                try
                {
                    if (!manager.TryApply(new(colors.Gamma, colors.Contrast, colors.Brightness, colors.Vibrance), out string? applyError))
                        throw new BackendFailure("unsupported", $"{manager.BackendName}: Color apply failed: {applyError ?? "driver refused the request without details"}");
                    // Only one saturation at a time: the driver's own (AMD channel or NVIDIA Digital Vibrance) wins.
                    bool driverSaturates = manager.DriverSaturation || colors.NvidiaDigitalVibrance is not (null or DesktopSaturation.Neutral);
                    saturationError = _saturation.Apply(driverSaturates ? DesktopSaturation.Neutral : colors.Vibrance, tint);
                    if (saturationError is not null) throw new BackendFailure("unsupported", $"Saturation apply failed: {saturationError}");
                    if (colors.NvidiaDigitalVibrance.HasValue && !_helper(NvidiaHelperRequest.SetVibrance(colors.NvidiaDigitalVibrance.Value)).Success)
                        throw new BackendFailure("unsupported", "NVIDIA vibrance apply failed");
                }
                finally { ColorWriteGuard.BeforeWrite = null; }
                _applied = colors;
                _lastFailure = null; Notify(revision, null);
            }
            catch (Exception ex)
            {
                _applied = null;
                string code = restoring ? "restore_failed" : ex is BackendFailure backend ? backend.Code : "apply_failed";
                string signature = code + ":" + ex.Message;
                if (_lastFailure != signature) { Program.LogError(ex, "Display color transaction (" + code + ")", directory); _lastFailure = signature; }
                Notify(revision, code);
                // Partial apply must immediately try to restore. Leave the marker on failure.
                if (colors is not null && !restoring && File.Exists(Marker)) Transition(null, DarkBoostTint.Neutral, revision, rollback: true);
                if (!File.Exists(Marker)) { _manager?.Dispose(); _manager = null; }
            }
        }
    }
}

}
