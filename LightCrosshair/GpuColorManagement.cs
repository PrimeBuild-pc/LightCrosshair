using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace LightCrosshair
{
    public enum GpuVendor
    {
        Unknown,
        Nvidia,
        Amd,
        Intel
    }

    public readonly record struct ColorAdjustment(int Gamma, int Contrast, int Brightness, int Vibrance);

    public sealed record ColorBackendInfo(
        string BackendName,
        GpuVendor Vendor,
        string AdapterDescription,
        bool IsVendorDriverPath,
        string StatusMessage);

    public interface IGpuColorManager : IDisposable
    {
        void IDisposable.Dispose() { }
        string BackendName { get; }
        GpuVendor Vendor { get; }
        string AdapterDescription { get; }
        bool IsVendorDriverPath { get; }
        // The last TryApply already saturated every display in the driver.
        bool DriverSaturation => false;
        string StatusMessage { get; }
        bool TryCaptureOriginalState(out string? error);
        bool TryApply(ColorAdjustment adjustment, out string? error);
        bool TryRestore(out string? error);
        ColorRecoverySnapshot CaptureRecovery() => throw new NotSupportedException();
        void LoadRecovery(ColorRecoverySnapshot snapshot) => throw new NotSupportedException();
    }

    internal readonly record struct GpuDetectionResult(GpuVendor Vendor, string AdapterDescription);

    internal static class GpuVendorDetector
    {
        private const int DISPLAY_DEVICE_ATTACHED_TO_DESKTOP = 0x00000001;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct DISPLAY_DEVICE
        {
            public int cb;

            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string DeviceName;

            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string DeviceString;

            public int StateFlags;

            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string DeviceID;

            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string DeviceKey;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool EnumDisplayDevices(string? lpDevice, uint iDevNum, ref DISPLAY_DEVICE lpDisplayDevice, uint dwFlags);

        public static GpuDetectionResult DetectPrimary()
        {
            DISPLAY_DEVICE best = default;
            bool found = false;

            for (uint i = 0; i < 16; i++)
            {
                DISPLAY_DEVICE dd = new DISPLAY_DEVICE
                {
                    cb = Marshal.SizeOf<DISPLAY_DEVICE>()
                };

                if (!EnumDisplayDevices(null, i, ref dd, 0))
                {
                    break;
                }

                if ((dd.StateFlags & DISPLAY_DEVICE_ATTACHED_TO_DESKTOP) == 0)
                {
                    continue;
                }

                best = dd;
                found = true;
                break;
            }

            if (!found)
            {
                return new GpuDetectionResult(GpuVendor.Unknown, "No attached adapter detected");
            }

            string combined = string.Join(" ", best.DeviceString ?? string.Empty, best.DeviceID ?? string.Empty);
            return new GpuDetectionResult(DetectVendor(combined), string.IsNullOrWhiteSpace(best.DeviceString) ? "Unknown adapter" : best.DeviceString);
        }

        private static GpuVendor DetectVendor(string source)
        {
            if (source.IndexOf("NVIDIA", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return GpuVendor.Nvidia;
            }

            if (source.IndexOf("AMD", StringComparison.OrdinalIgnoreCase) >= 0 ||
                source.IndexOf("Radeon", StringComparison.OrdinalIgnoreCase) >= 0 ||
                source.IndexOf("Advanced Micro Devices", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return GpuVendor.Amd;
            }

            if (source.IndexOf("Intel", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return GpuVendor.Intel;
            }

            return GpuVendor.Unknown;
        }
    }

    internal static class GpuColorManagerFactory
    {
        public static IGpuColorManager CreateDefault()
        {
            var detection = GpuVendorDetector.DetectPrimary();
            var win32 = new Win32GammaColorManager(detection);

            return detection.Vendor switch
            {
                GpuVendor.Nvidia => new NvidiaColorManager(detection, win32),
                GpuVendor.Amd => new AmdColorManager(detection, win32),
                _ => win32,
            };
        }
    }

    internal sealed class Win32GammaColorManager : IGpuColorManager
    {
        internal interface IDevices
        {
            IEnumerable<string> Names { get; }
            bool Read(string name, out GammaRamp ramp);
            bool Write(string name, GammaRamp ramp);
        }
        private sealed class Devices : IDevices
        {
            public IEnumerable<string> Names => System.Windows.Forms.Screen.AllScreens.Select(s => s.DeviceName);
            [DllImport("gdi32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr CreateDC(string driver, string? device, string? output, IntPtr init);
            [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr dc);
            [DllImport("gdi32.dll")] private static extern bool GetDeviceGammaRamp(IntPtr dc, out GammaRamp ramp);
            [DllImport("gdi32.dll")] private static extern bool SetDeviceGammaRamp(IntPtr dc, ref GammaRamp ramp);
            public bool Read(string name, out GammaRamp ramp)
            {
                var dc = CreateDC("DISPLAY", name.Length == 0 ? null : name, null, IntPtr.Zero);
                try { return GetDeviceGammaRamp(dc, out ramp); } finally { if (dc != IntPtr.Zero) DeleteDC(dc); }
            }
            public bool Write(string name, GammaRamp ramp)
            {
                var dc = CreateDC("DISPLAY", name.Length == 0 ? null : name, null, IntPtr.Zero);
                try { return SetDeviceGammaRamp(dc, ref ramp); } finally { if (dc != IntPtr.Zero) DeleteDC(dc); }
            }
        }
        [StructLayout(LayoutKind.Sequential)]
        public struct GammaRamp
        {
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 256)] public ushort[] Red;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 256)] public ushort[] Green;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 256)] public ushort[] Blue;
        }
        private readonly GpuDetectionResult _detection;
        private readonly IDevices _devices;
        private readonly Dictionary<string, GammaRamp> _originals = new();
        public Win32GammaColorManager(GpuDetectionResult detection, IDevices? devices = null)
        { _detection = detection; _devices = devices ?? new Devices(); }
        public string BackendName => "Win32 per-display gamma ramp";
        public GpuVendor Vendor => _detection.Vendor;
        public string AdapterDescription => _detection.AdapterDescription;
        public bool IsVendorDriverPath => false;
        public string StatusMessage => "Named display gamma ramps (SetDeviceGammaRamp).";
        public ColorRecoverySnapshot CaptureRecovery() => new()
        {
            Global = _originals.TryGetValue("", out var legacy) ? RampSnapshot.From(legacy) : null,
            Displays = _originals.Where(p => p.Key.Length != 0).ToDictionary(p => p.Key, p => RampSnapshot.From(p.Value))
        };
        public void LoadRecovery(ColorRecoverySnapshot snapshot)
        {
            _originals.Clear();
            foreach (var pair in snapshot.Displays) _originals.Add(pair.Key, pair.Value.ToRamp());
            if (snapshot.Global is not null) _originals[""] = snapshot.Global.ToRamp();
        }
        public bool TryCaptureOriginalState(out string? error)
        {
            if (_originals.Count != 0) { error = null; return true; }
            // Capture every attached output before the first write. A generic desktop
            // DC cannot expose ramps on several modern multi-monitor AMD drivers.
            var captured = new Dictionary<string, GammaRamp>();
            foreach (string name in _devices.Names)
            {
                if (!_devices.Read(name, out var ramp)) { error = $"GetDeviceGammaRamp refused {name}."; return false; }
                captured.Add(name, ramp);
            }
            foreach (var pair in captured) _originals.Add(pair.Key, pair.Value);
            error = captured.Count == 0 ? "No attached gamma display." : null;
            return error is null;
        }
        public bool TryApply(ColorAdjustment adjustment, out string? error)
        {
            if (!TryCaptureOriginalState(out error)) return false;
            var ramp = BuildRamp(adjustment);
            foreach (var name in _originals.Keys)
            {
                Core.ColorWriteGuard.BeforeWrite?.Invoke();
                if (!_devices.Write(name, ramp)) { error = $"SetDeviceGammaRamp refused {name}."; return false; }
            }
            error = null; return true;
        }
        public bool TryRestore(out string? error)
        {
            var failures = new List<string>();
            foreach (var pair in _originals)
                if (!_devices.Write(pair.Key, pair.Value)) failures.Add(pair.Key);
            foreach (var pair in _originals)
                if (!failures.Contains(pair.Key) && (!_devices.Read(pair.Key, out var actual) || !RampsMatch(pair.Value, actual)))
                    failures.Add(pair.Key);
            error = failures.Count == 0 ? null : "Gamma restoration could not be verified: " + string.Join(", ", failures);
            return error is null;
        }

        internal static bool RampsMatch(GammaRamp expected, GammaRamp actual) =>
            expected.Red.AsSpan().SequenceEqual(actual.Red) &&
            expected.Green.AsSpan().SequenceEqual(actual.Green) &&
            expected.Blue.AsSpan().SequenceEqual(actual.Blue);

        public static GammaRamp BuildRamp(ColorAdjustment adjustment)
        {
            double gammaPower = Math.Clamp(adjustment.Gamma / 100.0, 0.1, 3.0);
            double contrastScale = Math.Clamp(adjustment.Contrast / 100.0, 0.5, 1.5);
            double brightnessShift = Math.Clamp((adjustment.Brightness - 100) / 100.0, -0.5, 0.5);

            var ramp = new GammaRamp
            {
                Red = new ushort[256],
                Green = new ushort[256],
                Blue = new ushort[256],
            };

            for (int i = 0; i < 256; i++)
            {
                double n = i / 255.0;
                double gammaCorrected = Math.Pow(n, gammaPower);
                double luma = Math.Clamp((((gammaCorrected - 0.5) * contrastScale) + 0.5) + brightnessShift, 0.0, 1.0);

                // A per-channel ramp cannot change saturation: DesktopSaturation or the driver handles vibrance.
                ramp.Red[i] = ToUShort(luma);
                ramp.Green[i] = ToUShort(luma);
                ramp.Blue[i] = ToUShort(luma);
            }

            // Some drivers reject non-monotonic ramps.
            EnsureMonotonic(ramp.Red);
            EnsureMonotonic(ramp.Green);
            EnsureMonotonic(ramp.Blue);

            return ramp;
        }

        private static void EnsureMonotonic(ushort[] values)
        {
            if (values.Length == 0)
            {
                return;
            }

            for (int i = 1; i < values.Length; i++)
            {
                if (values[i] < values[i - 1])
                {
                    values[i] = values[i - 1];
                }
            }

            values[^1] = ushort.MaxValue;
        }

        private static ushort ToUShort(double value)
        {
            int scaled = (int)Math.Round(value * ushort.MaxValue);
            return (ushort)Math.Clamp(scaled, 0, ushort.MaxValue);
        }
    }

    internal abstract class DelegatingGpuColorManager : IGpuColorManager
    {
        public virtual void Dispose() => _fallback.Dispose();
        public virtual ColorRecoverySnapshot CaptureRecovery() => _fallback.CaptureRecovery();
        public virtual void LoadRecovery(ColorRecoverySnapshot snapshot) => _fallback.LoadRecovery(snapshot);
        private readonly IGpuColorManager _fallback;

        protected DelegatingGpuColorManager(IGpuColorManager fallback)
        {
            _fallback = fallback;
        }

        public abstract string BackendName { get; }
        public abstract GpuVendor Vendor { get; }
        public abstract string AdapterDescription { get; }
        public abstract bool IsVendorDriverPath { get; }
        public virtual bool DriverSaturation => false;
        public abstract string StatusMessage { get; }

        protected IGpuColorManager Fallback => _fallback;

        public virtual bool TryCaptureOriginalState(out string? error) => _fallback.TryCaptureOriginalState(out error);
        public virtual bool TryApply(ColorAdjustment adjustment, out string? error) => _fallback.TryApply(adjustment, out error);
        public virtual bool TryRestore(out string? error) => _fallback.TryRestore(out error);
    }

    internal sealed class NvidiaColorManager : DelegatingGpuColorManager
    {
        public override ColorRecoverySnapshot CaptureRecovery()
        {
            var snapshot = base.CaptureRecovery();
            foreach (var entry in _originalRampsByDisplay) snapshot.Displays[entry.Key] = RampSnapshot.From(entry.Value);
            return snapshot;
        }
        public override void LoadRecovery(ColorRecoverySnapshot snapshot)
        {
            base.LoadRecovery(snapshot);
            _originalRampsByDisplay.Clear();
            foreach (var entry in snapshot.Displays) _originalRampsByDisplay[entry.Key] = entry.Value.ToRamp();
            _win32FallbackPathTouched = true;
        }
        private const int NVAPI_OK = 0;
        private const int DISPLAY_DEVICE_ATTACHED_TO_DESKTOP = 0x00000001;
        private const int RASTERCAPS = 38;
        private const int RC_GAMMA_RAMP = 0x00000100;

        [DllImport("nvapi64.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int NvAPI_Disp_SetGammaRamp(int displayId, ref Win32GammaColorManager.GammaRamp ramp);

        [DllImport("nvapi64.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int NvAPI_Initialize();

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool EnumDisplayDevices(string? lpDevice, uint iDevNum, ref DISPLAY_DEVICE lpDisplayDevice, uint dwFlags);

        [DllImport("gdi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr CreateDC(string lpszDriver, string? lpszDevice, string? lpszOutput, IntPtr lpInitData);

        [DllImport("gdi32.dll", SetLastError = true)]
        private static extern bool DeleteDC(IntPtr hdc);

        [DllImport("gdi32.dll", SetLastError = true)]
        private static extern bool GetDeviceGammaRamp(IntPtr hDC, out Win32GammaColorManager.GammaRamp lpRamp);

        [DllImport("gdi32.dll", SetLastError = true)]
        private static extern bool SetDeviceGammaRamp(IntPtr hDC, ref Win32GammaColorManager.GammaRamp lpRamp);

        [DllImport("gdi32.dll")]
        private static extern int GetDeviceCaps(IntPtr hdc, int nIndex);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct DISPLAY_DEVICE
        {
            public int cb;

            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string DeviceName;

            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string DeviceString;

            public int StateFlags;

            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string DeviceID;

            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string DeviceKey;
        }

        private readonly record struct DisplayEndpoint(string DeviceName, int NvapiDisplayId);

        private readonly GpuDetectionResult _detection;
        private readonly bool _nvapiRuntimeAvailable;
        private readonly bool _nvapiInitialized;
        private readonly object _sync = new();
        private readonly Dictionary<string, Win32GammaColorManager.GammaRamp> _originalRampsByDisplay = new(StringComparer.OrdinalIgnoreCase);
        private readonly List<DisplayEndpoint> _activeDisplays = new();

        private bool _win32FallbackPathTouched;
        private bool _lastAppliedViaNvapi;
        private string _lastRuntimeState = "No color operation performed yet.";
        private string _lastHdrState = "HDR state not sampled yet.";

        public NvidiaColorManager(GpuDetectionResult detection, IGpuColorManager fallback)
            : base(fallback)
        {
            _detection = detection;
            _nvapiRuntimeAvailable = NativeLibrary.TryLoad("nvapi64.dll", out nint handle);
            if (_nvapiRuntimeAvailable)
            {
                NativeLibrary.Free(handle);
            }

            _nvapiInitialized = TryInitializeNvapi();
        }

        public override string BackendName
            => _nvapiInitialized
                ? (_lastAppliedViaNvapi
                    ? "NVIDIA (NVAPI multi-display active)"
                    : "NVIDIA (NVAPI + Win32 fallback policy)")
                : "NVIDIA (Per-display Win32 fallback)";

        public override GpuVendor Vendor => _detection.Vendor;
        public override string AdapterDescription => _detection.AdapterDescription;
        public override bool IsVendorDriverPath => _nvapiInitialized;
        public override string StatusMessage => _nvapiInitialized
            ? $"NVAPI initialized. {_lastRuntimeState} {_lastHdrState}"
            : $"NVAPI runtime not available. {_lastRuntimeState}";

        public override bool TryCaptureOriginalState(out string? error)
        {
            lock (_sync)
            {
                if (_originalRampsByDisplay.Count > 0)
                {
                    error = null;
                    return true;
                }

                if (!TryEnumerateNvidiaDisplays(out var displays, out var enumError))
                {
                    _lastRuntimeState = "No NVIDIA display endpoints detected for baseline capture.";
                    if (Fallback.TryCaptureOriginalState(out var fallbackError))
                    {
                        _win32FallbackPathTouched = true;
                        error = null;
                        return true;
                    }

                    error = $"NVIDIA baseline capture failed: {enumError} | Fallback capture failed: {fallbackError}";
                    return false;
                }

                _activeDisplays.Clear();
                _activeDisplays.AddRange(displays);

                int captured = 0;
                var failures = new List<string>();
                foreach (var endpoint in displays)
                {
                    if (TryCaptureDisplayBaseline(endpoint.DeviceName, out var ramp, out var captureError))
                    {
                        _originalRampsByDisplay[endpoint.DeviceName] = ramp;
                        captured++;
                    }
                    else if (!string.IsNullOrWhiteSpace(captureError))
                    {
                        failures.Add($"{endpoint.DeviceName}: {captureError}");
                    }
                }

                if (captured > 0)
                {
                    _lastRuntimeState = failures.Count == 0
                        ? $"Baseline captured for {captured} display(s)."
                        : $"Baseline captured for {captured}/{displays.Count} display(s).";
                    if (failures.Count > 0)
                    {
                        Program.LogDebug($"NVIDIA baseline partial capture. {string.Join(" | ", failures)}", nameof(NvidiaColorManager));
                    }

                    error = null;
                    return true;
                }

                if (Fallback.TryCaptureOriginalState(out var finalFallbackError))
                {
                    _win32FallbackPathTouched = true;
                    _lastRuntimeState = "NVIDIA per-display baseline unavailable; global fallback baseline captured.";
                    error = null;
                    return true;
                }

                error = failures.Count > 0
                    ? $"NVIDIA baseline capture failed: {string.Join(" | ", failures)} | Fallback capture failed: {finalFallbackError}"
                    : $"NVIDIA baseline capture failed: {enumError ?? "No readable gamma endpoints."} | Fallback capture failed: {finalFallbackError}";
                return false;
            }
        }

        public override bool TryApply(ColorAdjustment adjustment, out string? error)
        {
            lock (_sync)
            {
                bool hdrActive = DisplayColorEnvironment.IsHdrActive(out _lastHdrState);
                if (hdrActive)
                {
                    error = $"HDR is active. NVIDIA color application is aborted to prevent HDR gamma corruption. {_lastHdrState}";
                    _lastRuntimeState = "Apply blocked due to HDR active.";
                    return false;
                }

                if (_originalRampsByDisplay.Count == 0 && !TryCaptureOriginalState(out var captureError))
                {
                    error = captureError;
                    return false;
                }

                bool globalPrimaryApplied = Fallback.TryApply(adjustment, out var globalPrimaryError);
                if (globalPrimaryApplied)
                {
                    _win32FallbackPathTouched = true;
                }

                if (!TryEnumerateNvidiaDisplays(out var displays, out var enumError))
                {
                    if (globalPrimaryApplied)
                    {
                        _lastAppliedViaNvapi = false;
                        _lastRuntimeState = $"Global fallback applied; NVIDIA endpoint enumeration failed. {enumError}";
                        error = null;
                        return true;
                    }

                    if (Fallback.TryApply(adjustment, out var fallbackError))
                    {
                        _lastAppliedViaNvapi = false;
                        _win32FallbackPathTouched = true;
                        _lastRuntimeState = $"NVIDIA endpoint enumeration failed; global fallback applied. {enumError}";
                        error = null;
                        return true;
                    }

                    error = $"NVIDIA apply failed: {enumError} | Fallback apply failed: {fallbackError}";
                    return false;
                }

                _activeDisplays.Clear();
                _activeDisplays.AddRange(displays);

                var ramp = Win32GammaColorManager.BuildRamp(adjustment);
                int nvapiSuccess = 0;
                var nvapiFailures = new List<string>();

                if (_nvapiInitialized)
                {
                    foreach (var endpoint in displays)
                    {
                        int result;
                        try
                        {
                            var endpointRamp = ramp;
                            Core.ColorWriteGuard.BeforeWrite?.Invoke();
                            result = NvAPI_Disp_SetGammaRamp(endpoint.NvapiDisplayId, ref endpointRamp);
                        }
                        catch (Exception ex)
                        {
                            result = int.MinValue;
                            nvapiFailures.Add($"{endpoint.DeviceName}: exception={ex.Message}");
                            continue;
                        }

                        if (result == NVAPI_OK)
                        {
                            nvapiSuccess++;
                            continue;
                        }

                        nvapiFailures.Add($"{endpoint.DeviceName}: nvapiDisplayId={endpoint.NvapiDisplayId}, code={result}");
                    }
                }

                if (nvapiSuccess > 0)
                {
                    _lastAppliedViaNvapi = true;
                    if (nvapiFailures.Count > 0)
                    {
                        _lastRuntimeState = $"NVAPI partial success ({nvapiSuccess}/{displays.Count} display(s)).";
                        Program.LogDebug($"NVIDIA NVAPI partial apply. {string.Join(" | ", nvapiFailures)}", nameof(NvidiaColorManager));
                    }
                    else
                    {
                        _lastRuntimeState = $"NVAPI apply succeeded on {nvapiSuccess} display(s).";
                    }

                    if (!globalPrimaryApplied)
                    {
                        bool globalSyncOk = Fallback.TryApply(adjustment, out var globalSyncError);
                        if (globalSyncOk)
                        {
                            _win32FallbackPathTouched = true;
                            _lastRuntimeState += " Global fallback synchronized.";
                        }
                        else if (!string.IsNullOrWhiteSpace(globalSyncError))
                        {
                            Program.LogDebug($"NVIDIA NVAPI succeeded, but global fallback synchronization failed: {globalSyncError}", nameof(NvidiaColorManager));
                        }
                    }
                    else
                    {
                        _lastRuntimeState += " Global fallback already applied.";
                    }

                    error = null;
                    return true;
                }

                if (TryApplyPerDisplayWin32(displays, adjustment, out int win32Success, out var win32Failures))
                {
                    _lastAppliedViaNvapi = false;
                    _win32FallbackPathTouched = true;
                    _lastRuntimeState = win32Failures.Count == 0
                        ? $"Per-display Win32 apply succeeded on {win32Success} display(s)."
                        : $"Per-display Win32 partial success ({win32Success}/{displays.Count} display(s)).";

                    if (nvapiFailures.Count > 0)
                    {
                        Program.LogDebug($"NVIDIA NVAPI failed; per-display Win32 succeeded. {string.Join(" | ", nvapiFailures)}", nameof(NvidiaColorManager));
                    }

                    if (win32Failures.Count > 0)
                    {
                        Program.LogDebug($"NVIDIA per-display Win32 partial apply. {string.Join(" | ", win32Failures)}", nameof(NvidiaColorManager));
                    }

                    if (!globalPrimaryApplied)
                    {
                        bool globalSyncOk = Fallback.TryApply(adjustment, out var globalSyncError);
                        if (globalSyncOk)
                        {
                            _win32FallbackPathTouched = true;
                            _lastRuntimeState += " Global fallback synchronized.";
                        }
                        else if (!string.IsNullOrWhiteSpace(globalSyncError))
                        {
                            Program.LogDebug($"NVIDIA per-display apply succeeded, but global fallback synchronization failed: {globalSyncError}", nameof(NvidiaColorManager));
                        }
                    }
                    else
                    {
                        _lastRuntimeState += " Global fallback already applied.";
                    }

                    error = null;
                    return true;
                }

                if (globalPrimaryApplied)
                {
                    _lastAppliedViaNvapi = false;
                    _lastRuntimeState = "Global fallback applied while NVIDIA-specific paths were unavailable.";
                    error = null;
                    return true;
                }

                if (Fallback.TryApply(adjustment, out var globalFallbackError))
                {
                    _lastAppliedViaNvapi = false;
                    _win32FallbackPathTouched = true;
                    _lastRuntimeState = "NVAPI and per-display path failed; global fallback applied.";
                    error = null;
                    return true;
                }

                var reasons = new List<string>();
                if (nvapiFailures.Count > 0)
                {
                    reasons.Add($"NVAPI errors: {string.Join(" | ", nvapiFailures)}");
                }

                reasons.Add($"Per-display path failed: {string.Join(" | ", win32Failures)}");
                if (!string.IsNullOrWhiteSpace(globalPrimaryError))
                {
                    reasons.Add($"Primary global fallback failed: {globalPrimaryError}");
                }
                if (!string.IsNullOrWhiteSpace(globalFallbackError))
                {
                    reasons.Add($"Fallback failed: {globalFallbackError}");
                }

                error = string.Join(" | ", reasons);
                return false;
            }
        }

        public override bool TryRestore(out string? error)
        {
            lock (_sync)
            {
                var failures = new List<string>();

                foreach (var kvp in _originalRampsByDisplay)
                {
                    var ramp = kvp.Value;
                    if (!TrySetDisplayRamp(kvp.Key, ref ramp, out var restoreError))
                    {
                        failures.Add($"{kvp.Key}: {restoreError}");
                    }
                }

                bool fallbackOk = true;
                string? fallbackError = null;
                if (_win32FallbackPathTouched || _originalRampsByDisplay.Count == 0 || failures.Count > 0)
                {
                    fallbackOk = Fallback.TryRestore(out fallbackError);
                }

                foreach (var pair in _originalRampsByDisplay)
                {
                    if (!TryCaptureDisplayBaseline(pair.Key, out var actual, out var readError) ||
                        !Win32GammaColorManager.RampsMatch(pair.Value, actual))
                        failures.Add($"{pair.Key}: {readError ?? "gamma ramp readback did not match."}");
                }

                _win32FallbackPathTouched = false;
                _lastAppliedViaNvapi = false;

                if (failures.Count == 0 && fallbackOk)
                {
                    _originalRampsByDisplay.Clear();
                    _lastRuntimeState = "Display state restored.";
                    error = null;
                    return true;
                }

                var reasons = new List<string>();
                if (failures.Count > 0)
                {
                    reasons.Add($"Per-display restore failed: {string.Join(" | ", failures)}");
                }

                if (!fallbackOk)
                {
                    reasons.Add($"Fallback restore failed: {fallbackError}");
                }

                error = string.Join(" | ", reasons);
                return false;
            }
        }

        private bool TryInitializeNvapi()
        {
            if (!_nvapiRuntimeAvailable)
            {
                return false;
            }

            try
            {
                int result = NvAPI_Initialize();
                if (result == NVAPI_OK)
                {
                    return true;
                }

                Program.LogDebug($"NvAPI_Initialize returned code {result}.", nameof(NvidiaColorManager));
            }
            catch (Exception ex)
            {
                Program.LogDebug($"NvAPI_Initialize failed: {ex.Message}", nameof(NvidiaColorManager));
            }

            return false;
        }

        private bool TryEnumerateNvidiaDisplays(out List<DisplayEndpoint> displays, out string? error)
        {
            displays = new List<DisplayEndpoint>();
            int nvapiDisplayId = 0;

            for (uint i = 0; i < 32; i++)
            {
                var adapter = new DISPLAY_DEVICE { cb = Marshal.SizeOf<DISPLAY_DEVICE>() };
                if (!EnumDisplayDevices(null, i, ref adapter, 0))
                {
                    break;
                }

                if ((adapter.StateFlags & DISPLAY_DEVICE_ATTACHED_TO_DESKTOP) == 0)
                {
                    continue;
                }

                string combined = string.Join(" ", adapter.DeviceString ?? string.Empty, adapter.DeviceID ?? string.Empty);
                if (combined.IndexOf("NVIDIA", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    continue;
                }

                if (string.IsNullOrWhiteSpace(adapter.DeviceName))
                {
                    continue;
                }

                displays.Add(new DisplayEndpoint(adapter.DeviceName, nvapiDisplayId));
                nvapiDisplayId++;
            }

            if (displays.Count == 0)
            {
                error = "No active NVIDIA display endpoints reported by EnumDisplayDevices.";
                return false;
            }

            error = null;
            return true;
        }

        private bool TryCaptureDisplayBaseline(string deviceName, out Win32GammaColorManager.GammaRamp ramp, out string? error)
        {
            ramp = default;
            if (!TryOpenDisplayDc(deviceName, out var dc, out error))
            {
                return false;
            }

            try
            {
                int rasterCaps = GetDeviceCaps(dc, RASTERCAPS);
                if ((rasterCaps & RC_GAMMA_RAMP) == 0)
                {
                    Program.LogDebug(
                        $"Per-display baseline capture: gamma capability bit missing (RASTERCAPS=0x{rasterCaps:X}) on {deviceName}; attempting GetDeviceGammaRamp anyway.",
                        nameof(NvidiaColorManager));
                }

                if (!GetDeviceGammaRamp(dc, out ramp))
                {
                    int win32 = Marshal.GetLastWin32Error();
                    error = win32 == 0
                        ? "GetDeviceGammaRamp returned false while capturing per-display baseline."
                        : $"GetDeviceGammaRamp failed while capturing per-display baseline (Win32: {win32}).";
                    return false;
                }

                error = null;
                return true;
            }
            finally
            {
                _ = DeleteDC(dc);
            }
        }

        private bool TryApplyPerDisplayWin32(List<DisplayEndpoint> displays, ColorAdjustment adjustment, out int successCount, out List<string> failures)
        {
            successCount = 0;
            failures = new List<string>();

            foreach (var endpoint in displays)
            {
                var ramp = Win32GammaColorManager.BuildRamp(adjustment);
                if (TrySetDisplayRamp(endpoint.DeviceName, ref ramp, out var endpointError))
                {
                    successCount++;
                    continue;
                }

                failures.Add($"{endpoint.DeviceName}: {endpointError}");
            }

            return successCount > 0;
        }

        private bool TrySetDisplayRamp(string deviceName, ref Win32GammaColorManager.GammaRamp ramp, out string? error)
        {
            if (!TryOpenDisplayDc(deviceName, out var dc, out error))
            {
                return false;
            }

            try
            {
                int rasterCaps = GetDeviceCaps(dc, RASTERCAPS);
                if ((rasterCaps & RC_GAMMA_RAMP) == 0)
                {
                    Program.LogDebug(
                        $"Per-display apply: gamma capability bit missing (RASTERCAPS=0x{rasterCaps:X}) on {deviceName}; attempting SetDeviceGammaRamp anyway.",
                        nameof(NvidiaColorManager));
                }

                Core.ColorWriteGuard.BeforeWrite?.Invoke();
                if (!SetDeviceGammaRamp(dc, ref ramp))
                {
                    int win32 = Marshal.GetLastWin32Error();
                    error = win32 == 0
                        ? "SetDeviceGammaRamp returned false on per-display context."
                        : $"SetDeviceGammaRamp failed on per-display context (Win32: {win32}).";
                    return false;
                }

                error = null;
                return true;
            }
            finally
            {
                _ = DeleteDC(dc);
            }
        }

        private static bool TryOpenDisplayDc(string deviceName, out IntPtr dc, out string? error)
        {
            dc = CreateDC("DISPLAY", deviceName, null, IntPtr.Zero);
            if (dc == IntPtr.Zero)
            {
                int win32 = Marshal.GetLastWin32Error();
                error = win32 == 0
                    ? "CreateDC returned null for display context."
                    : $"CreateDC failed for display context (Win32: {win32}).";
                return false;
            }

            error = null;
            return true;
        }
    }

    internal sealed class AmdColorManager : DelegatingGpuColorManager
    {
        public override void Dispose() { _adlColorManager.Dispose(); base.Dispose(); }
        public override ColorRecoverySnapshot CaptureRecovery()
        {
            var snapshot = base.CaptureRecovery(); snapshot.AmdChannels = _adlColorManager.CaptureRecovery(); return snapshot;
        }
        public override void LoadRecovery(ColorRecoverySnapshot snapshot)
        { base.LoadRecovery(snapshot); _adlColorManager.LoadRecovery(snapshot.AmdChannels); _win32FallbackPathTouched = true; }
        private readonly GpuDetectionResult _detection;
        private readonly bool _adlxRuntimeAvailable;
        private readonly AmdAdlColorManager _adlColorManager;
        private string _lastRuntimeState = "Runtime not sampled yet.";
        private bool _lastAppliedViaDriverPath;
        private bool _driverSaturation;
        private bool _win32FallbackPathTouched;

        public AmdColorManager(GpuDetectionResult detection, IGpuColorManager fallback)
            : base(fallback)
        {
            _detection = detection;
            _adlxRuntimeAvailable = IsAdlxRuntimeAvailable();
            _adlColorManager = new AmdAdlColorManager();
        }

        public override string BackendName => _adlxRuntimeAvailable
            ? (_lastAppliedViaDriverPath
                ? "AMD (driver color API active)"
                : "AMD (driver color API + Win32 fallback policy)")
            : "AMD (Win32 fallback)";

        public override GpuVendor Vendor => _detection.Vendor;
        public override string AdapterDescription => _detection.AdapterDescription;
        public override bool IsVendorDriverPath => _adlColorManager.IsAvailable;
        public override bool DriverSaturation => _driverSaturation;
        public override string StatusMessage => _adlxRuntimeAvailable
            ? $"AMD driver runtime detected. {_adlColorManager.AvailabilityMessage} {_lastRuntimeState}"
            : "AMD driver runtime not found; using global Win32 gamma ramp.";

        public override bool TryCaptureOriginalState(out string? error)
        {
            bool adlOk = _adlColorManager.TryCaptureOriginalState(out var adlError);
            bool win32Ok = Fallback.TryCaptureOriginalState(out var win32Error);

            if (adlOk || win32Ok)
            {
                error = null;
                return true;
            }

            error = string.IsNullOrWhiteSpace(adlError)
                ? win32Error
                : $"AMD baseline capture failed: {adlError} | Win32 baseline capture failed: {win32Error}";
            return false;
        }

        public override bool TryApply(ColorAdjustment adjustment, out string? error)
        {
            bool hdrActive = DisplayColorEnvironment.IsHdrActive(out string hdrDetails);
            _lastRuntimeState = hdrDetails;

            if (hdrActive)
            {
                error = $"HDR is active. AMD color application is aborted to prevent HDR gamma corruption. {hdrDetails}";
                return false;
            }

            string? adlError = null;
            bool adlCaptureOk = _adlColorManager.TryCaptureOriginalState(out var adlCaptureError);
            // All displays or none: a partial driver saturation plus the desktop effect would apply twice.
            _driverSaturation = adlCaptureOk && _adlColorManager.SaturatesEveryDisplay(System.Windows.Forms.SystemInformation.MonitorCount);
            if (adlCaptureOk && _adlColorManager.TryApply(_driverSaturation ? adjustment : adjustment with { Vibrance = DesktopSaturation.Neutral }, out adlError))
            {
                _lastAppliedViaDriverPath = true;
                if (_driverSaturation && !_adlColorManager.SaturationApplied)
                { error = "AMD driver refused saturation on a display that supports it."; return false; }

                // A neutral gamma must preserve the existing calibration and needs
                // no Win32 gamma support. Some modern AMD outputs expose ADL color
                // controls but reject gamma ramps entirely.
                if (adjustment.Gamma == 100)
                {
                    // A live change from another gamma back to neutral puts the captured ramp back.
                    if (_win32FallbackPathTouched && !Fallback.TryRestore(out string? neutralError))
                    { error = $"AMD driver path OK, but the neutral gamma ramp could not be restored: {neutralError}"; return false; }
                    _win32FallbackPathTouched = false;
                    error = null; return true;
                }
                // ADL natively lacks Gamma handling via this API; it only sets brightness/contrast/saturation.
                // We MUST delegate the Gamma curve to the Win32 fall-back to actually apply the Gamma value.
                // We pass standard neutral values (100, 100, 50) so we don't multiply the already applied ADL values.
                var gammaOnlyAdjustment = new ColorAdjustment(adjustment.Gamma, 100, 100, 50);
                if (Fallback.TryApply(gammaOnlyAdjustment, out string? win32GammaError))
                {
                    _win32FallbackPathTouched = true;
                }
                else
                {
                    // The transaction owner logs the returned vendor error once.
                    error = $"AMD driver path OK, but Win32 Gamma fallback failed: {win32GammaError}";
                    return false;
                }

                error = null;
                return true;
            }

            if (!adlCaptureOk)
            {
                adlError = $"Driver baseline capture failed: {adlCaptureError}";
            }

            _lastAppliedViaDriverPath = false;
            _driverSaturation = false;

            if (Fallback.TryApply(adjustment, out var win32Error))
            {
                _win32FallbackPathTouched = true;
                error = null;
                return true;
            }

            error = string.IsNullOrWhiteSpace(adlError)
                ? win32Error
                : $"AMD driver path failed: {adlError} | Win32 fallback failed: {win32Error}";
            return false;
        }

        public override bool TryRestore(out string? error)
        {
            string? adlError = null, gammaError = null;
            bool adl = !_adlColorManager.HasCapturedOriginalState || _adlColorManager.TryRestore(out adlError);
            bool gamma = !_win32FallbackPathTouched || Fallback.TryRestore(out gammaError);
            if (gamma) _win32FallbackPathTouched = false;
            error = adl && gamma ? null : $"Original display colors could not be fully restored. ADL: {adlError ?? "OK"}; gamma: {gammaError ?? "OK"}";
            return adl && gamma;
        }

        private static bool IsAdlxRuntimeAvailable()
        {
            string[] candidates = { "amdadlx.dll", "atiadlxx.dll", "atiadlxy.dll" };
            foreach (var dll in candidates)
            {
                if (NativeLibrary.TryLoad(dll, out nint handle))
                {
                    NativeLibrary.Free(handle);
                    return true;
                }
            }

            return false;
        }
    }
}
