#nullable enable

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using LightCrosshair.GpuDriver;
using NvAPIWrapper;
using NvAPIWrapper.Display;
using NvAPIWrapper.DRS;
using NvAPIWrapper.Native;

namespace LightCrosshair.GpuDriver
{
    /// <summary>
    /// NVIDIA GPU driver integration using NvAPIWrapper.Net.
    /// Provides frame rate limiting via DRS and digital vibrance control.
    /// All methods are safe to call on systems without NVIDIA hardware (return false gracefully).
    /// </summary>
    public sealed class NvidiaDriverService : IGpuDriverService
    {
        private GpuDetectionResult _detectionResult = GpuDetectionResult.Unknown();
        private bool _initialized;
        private readonly Dictionary<(string Target, uint SettingId), NvidiaProfileSettingBackup> _lastBackups = new();

        public bool TryInitializeForIsolatedOperation(out string errorMessage)
        {
            try
            {
                NVIDIA.Initialize();
                _initialized = true;
                errorMessage = string.Empty;
                return true;
            }
            catch (AccessViolationException ex)
            {
                _initialized = false;
                errorMessage = $"NVIDIA driver call failed: {ex.Message}";
                return false;
            }
            catch (Exception ex)
            {
                _initialized = false;
                errorMessage = ex.Message;
                return false;
            }
        }

        /// <inheritdoc />
        public GpuDetectionResult Detect()
        {
            try
            {
                NVIDIA.Initialize();
                _initialized = true;

                GpuVendorKind vendor = GpuDetectionService.DetectVendor(out string adapterDescription);

                var capabilities = ProbeCapabilities();

                _detectionResult = new GpuDetectionResult
                {
                    Vendor = vendor,
                    AdapterDescription = adapterDescription,
                    IsDriverApiAvailable = true,
                    DriverApiStatusMessage = "NVIDIA driver API initialized successfully",
                    Capabilities = capabilities
                };

                return _detectionResult;
            }
            catch (Exception ex)
            {
                _initialized = false;
                Debug.WriteLine($"[NvidiaDriverService] NVIDIA initialization failed: {ex.Message}");
                return _detectionResult = GpuDetectionResult.Unknown();
            }
        }

        /// <summary>Runs the per-feature driver probes; call after <see cref="TryInitializeForIsolatedOperation"/>.</summary>
        public GpuCapabilities ProbeCapabilitiesForHelper() => _initialized ? ProbeCapabilities() : GpuCapabilities.None();

        /// <inheritdoc />
        public GpuCapabilities GetCapabilities()
        {
            return _detectionResult.Capabilities;
        }

        /// <inheritdoc />
        public bool TrySetNvidiaFpsCap(int targetFps, string? applicationExePath, out string errorMessage)
        {
            if (!_initialized)
            {
                errorMessage = "NVIDIA driver API not available";
                return false;
            }

            if (targetFps < 0 || targetFps > 1000 || (targetFps > 0 && targetFps < 15))
            {
                errorMessage = "targetFps must be 0 (disable) or between 15 and 1000";
                return false;
            }

            if (string.IsNullOrWhiteSpace(applicationExePath))
            {
                errorMessage =
                    "Select a target application before applying an NVIDIA driver FPS cap. " +
                    "Global profile fallback is not available. Go to Display Settings and set a Target Process.";
                return false;
            }

            try
            {
                using var session = DriverSettingsSession.CreateAndLoad();

                if (ResolveFrameRateLimiterId() is not uint limiterId)
                {
                    errorMessage = NoFrameRateLimiterMessage;
                    return false;
                }

                var profile = ResolveOrCreateProfile(session, applicationExePath, out string? profileNote);
                if (profile == null)
                {
                    errorMessage = profileNote ?? "Could not resolve or create an application profile.";
                    return false;
                }

                errorMessage = string.Empty;

                profile.SetSetting(limiterId, (uint)targetFps);
                session.Save();

                return true;
            }
            catch (AccessViolationException ex)
            {
                errorMessage = $"NVIDIA driver call failed: {ex.Message}";
                return false;
            }
            catch (Exception ex)
            {
                errorMessage = ex.Message;
                return false;
            }
        }

        /// <inheritdoc />
        public bool TryClearNvidiaFpsCap(string? applicationExePath, out string errorMessage)
        {
            if (!_initialized)
            {
                errorMessage = "NVIDIA driver API not available";
                return false;
            }

            if (string.IsNullOrWhiteSpace(applicationExePath))
            {
                errorMessage =
                    "Select a target application before clearing an NVIDIA driver FPS cap. " +
                    "Global profile fallback is not available. Go to Display Settings and set a Target Process.";
                return false;
            }

            try
            {
                using var session = DriverSettingsSession.CreateAndLoad();

                if (ResolveFrameRateLimiterId() is not uint limiterId)
                {
                    errorMessage = NoFrameRateLimiterMessage;
                    return false;
                }

                var profile = ResolveExistingProfile(session, applicationExePath, out string? profileNote);
                if (profile == null)
                {
                    errorMessage = profileNote ?? "No application profile found to clear.";
                    return false;
                }

                profile.SetSetting(limiterId, 0u);
                session.Save();

                errorMessage = string.Empty;
                return true;
            }
            catch (AccessViolationException ex)
            {
                errorMessage = $"NVIDIA driver call failed: {ex.Message}";
                return false;
            }
            catch (Exception ex)
            {
                errorMessage = ex.Message;
                return false;
            }
        }

        /// <inheritdoc />
        public bool TryGetNvidiaFpsCap(string? applicationExePath, out int currentFps, out string statusMessage)
        {
            currentFps = 0;

            if (!_initialized)
            {
                statusMessage = "NVIDIA driver API not available";
                return false;
            }

            if (string.IsNullOrWhiteSpace(applicationExePath))
            {
                statusMessage = "No target application configured. Set a Target Process in Display Settings to read an FPS cap.";
                return false;
            }

            try
            {
                using var session = DriverSettingsSession.CreateAndLoad();

                // Read-only: find existing profile, do NOT create one.
                var profile = ResolveExistingProfile(session, applicationExePath, out _);

                if (profile == null)
                {
                    currentFps = 0;
                    string exeName = Path.GetFileName(applicationExePath);
                    statusMessage = $"No FPS cap (no profile found for '{exeName}')";
                    return true;
                }

                if (ResolveFrameRateLimiterId() is not uint limiterId)
                {
                    statusMessage = NoFrameRateLimiterMessage;
                    return false;
                }

                var setting = profile.GetSetting(limiterId);
                currentFps = (int)(uint)setting.CurrentValue;
                statusMessage = currentFps == 0 ? "No cap" : $"{currentFps} FPS cap active";

                return true;
            }
            catch (AccessViolationException ex)
            {
                currentFps = 0;
                statusMessage = $"NVIDIA driver call failed: {ex.Message}";
                return false;
            }
            catch (Exception ex)
            {
                currentFps = 0;
                statusMessage = ex.Message;
                return false;
            }
        }

        /// <inheritdoc />
        public NvidiaProfileAuditResult AuditNvidiaProfileSettings(string? applicationExePath)
        {
            if (!_initialized)
            {
                return NvidiaProfileAuditResult.Unsupported("NVIDIA driver API not available");
            }

            if (string.IsNullOrWhiteSpace(applicationExePath))
            {
                return NvidiaProfileAuditResult.InvalidTarget("Select a target application before auditing NVIDIA profile settings.");
            }

            try
            {
                using var session = DriverSettingsSession.CreateAndLoad();
                var profile = ResolveExistingProfile(session, applicationExePath, out string? profileNote);

                if (profile == null)
                {
                    return NvidiaProfileAuditResult.FromStatus(
                        NvidiaProfileAuditStatus.NoProfile,
                        applicationExePath,
                        null,
                        profileNote ?? "No NVIDIA application profile found for the target application.");
                }

                var items = NvidiaProfileSettingCatalog.All
                    .Select(definition => ReadProfileSetting(profile, definition))
                    .ToArray();

                return new NvidiaProfileAuditResult(
                    NvidiaProfileAuditStatus.Present,
                    applicationExePath,
                    profile.Name,
                    items,
                    $"NVIDIA profile '{profile.Name}' audited.");
            }
            catch (AccessViolationException ex)
            {
                return NvidiaProfileAuditResult.FromStatus(
                    NvidiaProfileAuditStatus.Error,
                    applicationExePath,
                    null,
                    $"NVIDIA driver call failed: {ex.Message}");
            }
            catch (Exception ex)
            {
                return NvidiaProfileAuditResult.FromStatus(
                    NvidiaProfileAuditStatus.Error,
                    applicationExePath,
                    null,
                    ex.Message);
            }
        }

        /// <inheritdoc />
        public NvidiaProfileSettingWriteResult ApplyNvidiaProfileSetting(
            string? applicationExePath,
            NvidiaProfileSettingWriteRequest request,
            string lightCrosshairVersion)
        {
            if (!_initialized)
            {
                return NvidiaProfileSettingWriteResult.FromStatus(
                    NvidiaProfileWriteStatus.Unsupported,
                    "NVIDIA driver API not available",
                    applicationExePath ?? string.Empty);
            }

            var validation = NvidiaProfileSettingWriteCatalog.ValidateRequest(applicationExePath, request);
            if (!validation.IsValid)
            {
                return NvidiaProfileSettingWriteResult.FromStatus(
                    validation.Status,
                    validation.StatusText,
                    applicationExePath ?? string.Empty);
            }

            var writeDefinition = validation.Definition!;
            string targetApplicationPath = applicationExePath!.Trim();

            try
            {
                using var session = DriverSettingsSession.CreateAndLoad();
                var profile = ResolveOrCreateProfile(session, targetApplicationPath, out string? profileNote);
                if (profile == null)
                {
                    return NvidiaProfileSettingWriteResult.FromStatus(
                        NvidiaProfileWriteStatus.NoProfile,
                        profileNote ?? "Could not resolve or create an application profile.",
                        targetApplicationPath);
                }

                bool wasPresent = TryReadProfileSetting(profile, request.SettingId, out uint previousRawValue);
                var backup = new NvidiaProfileSettingBackup(
                    targetApplicationPath,
                    profile.Name,
                    request.SettingId,
                    wasPresent,
                    wasPresent ? previousRawValue : null,
                    request.RawValue,
                    DateTimeOffset.Now,
                    lightCrosshairVersion);

                profile.SetSetting(request.SettingId, request.RawValue);
                session.Save();

                _lastBackups[(NormalizeBackupTarget(targetApplicationPath), request.SettingId)] = backup;

                return NvidiaProfileSettingWriteResult.FromStatus(
                    NvidiaProfileWriteStatus.Success,
                    $"{writeDefinition.DisplayName} set to {writeDefinition.FormatFriendlyValue(request.RawValue)} for the selected application profile.",
                    targetApplicationPath,
                    profile.Name,
                    backup);
            }
            catch (AccessViolationException ex)
            {
                return NvidiaProfileSettingWriteResult.FromStatus(
                    NvidiaProfileWriteStatus.Error,
                    $"NVIDIA driver call failed: {ex.Message}",
                    targetApplicationPath);
            }
            catch (Exception ex)
            {
                return NvidiaProfileSettingWriteResult.FromStatus(
                    NvidiaProfileWriteStatus.Error,
                    ex.Message,
                    targetApplicationPath);
            }
        }

        /// <inheritdoc />
        public NvidiaProfileSettingWriteResult RestoreNvidiaProfileSetting(string? applicationExePath, uint settingId)
        {
            if (!_initialized)
            {
                return NvidiaProfileSettingWriteResult.FromStatus(
                    NvidiaProfileWriteStatus.Unsupported,
                    "NVIDIA driver API not available",
                    applicationExePath ?? string.Empty);
            }

            if (string.IsNullOrWhiteSpace(applicationExePath))
            {
                return NvidiaProfileSettingWriteResult.FromStatus(
                    NvidiaProfileWriteStatus.InvalidTarget,
                    "Select a target application before restoring NVIDIA profile controls.",
                    string.Empty);
            }

            if (!NvidiaProfileSettingWriteCatalog.TryGet(settingId, out var writeDefinition))
            {
                return NvidiaProfileSettingWriteResult.FromStatus(
                    NvidiaProfileWriteStatus.NotAllowed,
                    "This NVIDIA profile setting is not restorable from LightCrosshair.",
                    applicationExePath);
            }

            if (!_lastBackups.TryGetValue((NormalizeBackupTarget(applicationExePath), settingId), out var backup))
            {
                return NvidiaProfileSettingWriteResult.FromStatus(
                    NvidiaProfileWriteStatus.RestoreUnavailable,
                    "No LightCrosshair backup is available for this setting in the current session.",
                    applicationExePath);
            }

            try
            {
                using var session = DriverSettingsSession.CreateAndLoad();
                var profile = ResolveExistingProfile(session, applicationExePath, out string? profileNote);
                if (profile == null)
                {
                    return NvidiaProfileSettingWriteResult.FromStatus(
                        NvidiaProfileWriteStatus.NoProfile,
                        profileNote ?? "No application profile found to restore.",
                        applicationExePath);
                }

                bool currentPresent = TryReadProfileSetting(profile, settingId, out uint currentValue);
                if (!currentPresent || currentValue != backup.WrittenRawValue)
                {
                    return NvidiaProfileSettingWriteResult.FromStatus(
                        NvidiaProfileWriteStatus.Conflict,
                        "Current driver value changed since LightCrosshair wrote it. Restore was not applied.",
                        applicationExePath,
                        profile.Name,
                        backup);
                }

                if (!backup.WasPresent)
                {
                    return NvidiaProfileSettingWriteResult.FromStatus(
                        NvidiaProfileWriteStatus.RestoreUnavailable,
                        "Previous state was absent, but NvAPIWrapper does not expose a setting delete/remove API here. Restore was not applied.",
                        applicationExePath,
                        profile.Name,
                        backup);
                }

                profile.SetSetting(settingId, backup.PreviousRawValue!.Value);
                session.Save();

                _lastBackups.Remove((NormalizeBackupTarget(applicationExePath), settingId));

                return NvidiaProfileSettingWriteResult.FromStatus(
                    NvidiaProfileWriteStatus.Success,
                    $"{writeDefinition.DisplayName} restored to {writeDefinition.FormatFriendlyValue(backup.PreviousRawValue.Value)}.",
                    applicationExePath,
                    profile.Name,
                    backup);
            }
            catch (AccessViolationException ex)
            {
                return NvidiaProfileSettingWriteResult.FromStatus(
                    NvidiaProfileWriteStatus.Error,
                    $"NVIDIA driver call failed: {ex.Message}",
                    applicationExePath,
                    backup.ProfileName,
                    backup);
            }
            catch (Exception ex)
            {
                return NvidiaProfileSettingWriteResult.FromStatus(
                    NvidiaProfileWriteStatus.Error,
                    ex.Message,
                    applicationExePath,
                    backup.ProfileName,
                    backup);
            }
        }

        public NvidiaProfileSettingWriteResult RestoreNvidiaProfileSettingFromBackup(NvidiaProfileSettingBackup backup)
        {
            if (!_initialized)
            {
                return NvidiaProfileSettingWriteResult.FromStatus(
                    NvidiaProfileWriteStatus.Unsupported,
                    "NVIDIA driver API not available",
                    backup.TargetApplicationPath,
                    backup.ProfileName,
                    backup);
            }

            if (!NvidiaProfileSettingWriteCatalog.TryGet(backup.SettingId, out var writeDefinition))
            {
                return NvidiaProfileSettingWriteResult.FromStatus(
                    NvidiaProfileWriteStatus.NotAllowed,
                    "This NVIDIA profile setting is not restorable from LightCrosshair.",
                    backup.TargetApplicationPath,
                    backup.ProfileName,
                    backup);
            }

            try
            {
                using var session = DriverSettingsSession.CreateAndLoad();
                var profile = ResolveExistingProfile(session, backup.TargetApplicationPath, out string? profileNote);
                if (profile == null)
                {
                    return NvidiaProfileSettingWriteResult.FromStatus(
                        NvidiaProfileWriteStatus.NoProfile,
                        profileNote ?? "No application profile found to restore.",
                        backup.TargetApplicationPath,
                        backup.ProfileName,
                        backup);
                }

                bool currentPresent = TryReadProfileSetting(profile, backup.SettingId, out uint currentValue);
                if (!currentPresent || currentValue != backup.WrittenRawValue)
                {
                    return NvidiaProfileSettingWriteResult.FromStatus(
                        NvidiaProfileWriteStatus.Conflict,
                        "Current driver value changed since LightCrosshair wrote it. Restore was not applied.",
                        backup.TargetApplicationPath,
                        profile.Name,
                        backup);
                }

                if (!backup.WasPresent)
                {
                    return NvidiaProfileSettingWriteResult.FromStatus(
                        NvidiaProfileWriteStatus.RestoreUnavailable,
                        "Previous state was absent, but NvAPIWrapper does not expose a setting delete/remove API here. Restore was not applied.",
                        backup.TargetApplicationPath,
                        profile.Name,
                        backup);
                }

                profile.SetSetting(backup.SettingId, backup.PreviousRawValue!.Value);
                session.Save();

                return NvidiaProfileSettingWriteResult.FromStatus(
                    NvidiaProfileWriteStatus.Success,
                    $"{writeDefinition.DisplayName} restored to {writeDefinition.FormatFriendlyValue(backup.PreviousRawValue.Value)}.",
                    backup.TargetApplicationPath,
                    profile.Name,
                    backup);
            }
            catch (AccessViolationException ex)
            {
                return NvidiaProfileSettingWriteResult.FromStatus(
                    NvidiaProfileWriteStatus.Error,
                    $"NVIDIA driver call failed: {ex.Message}",
                    backup.TargetApplicationPath,
                    backup.ProfileName,
                    backup);
            }
            catch (Exception ex)
            {
                return NvidiaProfileSettingWriteResult.FromStatus(
                    NvidiaProfileWriteStatus.Error,
                    ex.Message,
                    backup.TargetApplicationPath,
                    backup.ProfileName,
                    backup);
            }
        }

        /// <inheritdoc />
        public bool TrySetNvidiaVibrance(int vibrance, out string errorMessage)
        {
            if (!_initialized)
            {
                errorMessage = "NVIDIA driver API not available";
                return false;
            }

            if (vibrance < 0 || vibrance > 100)
            {
                errorMessage = "Vibrance must be between 0 and 100";
                return false;
            }

            try
            {
                var displays = Display.GetDisplays();

                if (displays.Length == 0)
                {
                    errorMessage = "No NVIDIA displays found";
                    return false;
                }

                var dvcInfo = DisplayApi.GetDVCInfo(displays[0].Handle);
                int level = (int)(vibrance / 100.0 * (dvcInfo.MaximumLevel - dvcInfo.MinimumLevel) + dvcInfo.MinimumLevel);

                DisplayApi.SetDVCLevel(displays[0].Handle, level);

                errorMessage = string.Empty;
                return true;
            }
            catch (Exception ex)
            {
                errorMessage = ex.Message;
                return false;
            }
        }

        /// <inheritdoc />
        public bool TryGetNvidiaVibrance(out int vibrance, out string statusMessage)
        {
            vibrance = 0;

            if (!_initialized)
            {
                statusMessage = "NVIDIA driver API not available";
                return false;
            }

            try
            {
                var displays = Display.GetDisplays();

                if (displays.Length == 0)
                {
                    statusMessage = "No NVIDIA displays found";
                    return false;
                }

                var dvcInfo = DisplayApi.GetDVCInfo(displays[0].Handle);
                vibrance = (int)((dvcInfo.CurrentLevel - dvcInfo.MinimumLevel) / (double)(dvcInfo.MaximumLevel - dvcInfo.MinimumLevel) * 100);
                statusMessage = $"Vibrance: {vibrance}% (driver level: {dvcInfo.CurrentLevel})";

                return true;
            }
            catch (AccessViolationException ex)
            {
                vibrance = 0;
                statusMessage = $"NVIDIA driver call failed: {ex.Message}";
                return false;
            }
            catch (Exception ex)
            {
                vibrance = 0;
                statusMessage = ex.Message;
                return false;
            }
        }

        internal NvidiaVibranceState? CaptureVibranceState()
        {
            if (!_initialized) return null;
            try
            {
                var display = Display.GetDisplays().FirstOrDefault();
                return display is null ? null : new(display.Name, DisplayApi.GetDVCInfo(display.Handle).CurrentLevel);
            }
            catch (Exception ex) { Program.LogError(ex, "Capture NVIDIA vibrance"); return null; }
        }

        internal bool RestoreVibranceState(NvidiaVibranceState state)
        {
            if (!_initialized) return false;
            try
            {
                var display = Display.GetDisplays().FirstOrDefault(d => string.Equals(d.Name, state.DisplayName, StringComparison.OrdinalIgnoreCase));
                if (display is null) return false;
                var range = DisplayApi.GetDVCInfo(display.Handle);
                if (state.RawLevel < range.MinimumLevel || state.RawLevel > range.MaximumLevel) return false;
                DisplayApi.SetDVCLevel(display.Handle, state.RawLevel);
                return DisplayApi.GetDVCInfo(display.Handle).CurrentLevel == state.RawLevel;
            }
            catch (Exception ex) { Program.LogError(ex, "Restore NVIDIA vibrance"); return false; }
        }

        /// <inheritdoc />
        public bool TryGetAmdChillStatus(out bool isEnabled, out int minFps, out int maxFps, out string statusMessage)
        {
            isEnabled = false;
            minFps = 0;
            maxFps = 0;
            statusMessage = "Not supported on NVIDIA hardware";
            return false;
        }

        /// <inheritdoc />
        public bool TrySetAmdChill(bool enable, int minFps, int maxFps, out string errorMessage)
        {
            errorMessage = "Not supported on NVIDIA hardware";
            return false;
        }

        /// <inheritdoc />
        public bool TryGetAmdFreeSyncStatus(out bool isSupported, out bool isEnabled, out string statusMessage)
        {
            isSupported = false;
            isEnabled = false;
            statusMessage = "Not supported on NVIDIA hardware";
            return false;
        }

        /// <summary>
        /// Probes available NVIDIA driver capabilities.
        /// </summary>
        private static GpuCapabilities ProbeCapabilities()
        {
            var fpsCapStatus = ProbeFpsCap();
            var vibranceStatus = ProbeVibrance();
            // G-Sync is not exposed through NvAPIWrapper.Net; mark as unsupported.
            // AMD features are unsupported on NVIDIA hardware.

            return new GpuCapabilities
            {
                NvidiaFpsCap = fpsCapStatus,
                NvidiaColorVibrance = vibranceStatus,
                AmdColorManagement = GpuCapabilityStatus.Unsupported,
                AmdChill = GpuCapabilityStatus.Unsupported,
                NvidiaGSync = GpuCapabilityStatus.Unsupported,
                AmdFreeSync = GpuCapabilityStatus.Unsupported
            };
        }

        private const string NoFrameRateLimiterMessage = "This NVIDIA driver exposes no frame rate limiter setting.";

        /// <summary>
        /// The frame rate limiter this driver exposes, newest first; null when it has none.
        /// Driver 616.64 no longer lists the legacy PS_FRAMERATE_LIMITER that 2.0 wrote.
        /// </summary>
        private static uint? ResolveFrameRateLimiterId() =>
            NvidiaProfileSettingCatalog.PickFrameRateLimiter(NvAPIWrapper.Native.DRSApi.EnumAvailableSettingIds());

        /// <summary>
        /// Probes whether the DRS (Driver Settings) API opens and the driver exposes a frame rate limiter.
        /// </summary>
        private static GpuCapabilityStatus ProbeFpsCap()
        {
            try
            {
                // Disposing once destroys the DRS session; a second Dispose crashed the helper (0xC0000005 in DRSApi.DestroySession).
                using var session = DriverSettingsSession.CreateAndLoad();
                return ResolveFrameRateLimiterId() is null ? GpuCapabilityStatus.Unsupported : GpuCapabilityStatus.Supported;
            }
            catch
            {
                return GpuCapabilityStatus.Unavailable;
            }
        }

        /// <summary>
        /// Probes whether the digital vibrance API is accessible.
        /// </summary>
        private static GpuCapabilityStatus ProbeVibrance()
        {
            try
            {
                var displays = Display.GetDisplays();
                if (displays.Length == 0)
                    return GpuCapabilityStatus.Unavailable;

                var dvcInfo = DisplayApi.GetDVCInfo(displays[0].Handle);
                return GpuCapabilityStatus.Supported;
            }
            catch
            {
                return GpuCapabilityStatus.Unavailable;
            }
        }

        /// <summary>
        /// Resolves or creates a DRS application-specific profile for the given executable path.
        /// Does NOT fall back to global profile. Returns null if no profile can be found or created.
        /// </summary>
        private static DriverSettingsProfile? ResolveOrCreateProfile(
            DriverSettingsSession session,
            string applicationExePath,
            out string? errorMessage)
        {
            var profile = ResolveExistingProfile(session, applicationExePath, out errorMessage);
            if (profile != null)
                return profile;

            if (errorMessage != null)
                return null;

            string exeName = Path.GetFileName(applicationExePath);

            // Create a new profile for this application
            try
            {
                profile = DriverSettingsProfile.CreateProfile(session, "LightCrosshair_" + exeName, null);
                ProfileApplication.CreateApplication(profile, exeName, exeName, null, null, false, null);
                return profile;
            }
            catch (Exception ex)
            {
                errorMessage = $"Could not create and bind application profile for '{exeName}': {ex.Message}";
                return null;
            }
        }

        /// <summary>
        /// Resolves an existing DRS profile without creating or modifying driver state.
        /// </summary>
        private static DriverSettingsProfile? ResolveExistingProfile(
            DriverSettingsSession session,
            string applicationExePath,
            out string? errorMessage)
        {
            errorMessage = null;

            string exeName = Path.GetFileName(applicationExePath);
            if (string.IsNullOrWhiteSpace(exeName))
            {
                errorMessage = "Target application path does not contain an executable name.";
                return null;
            }

            var profile = session.FindApplicationProfile(applicationExePath);
            if (profile != null)
                return profile;

            return session.FindApplicationProfile(exeName);
        }

        private static NvidiaProfileSettingAuditItem ReadProfileSetting(
            DriverSettingsProfile profile,
            NvidiaProfileSettingDefinition definition)
        {
            try
            {
                var setting = profile.GetSetting(definition.SettingId);
                uint rawValue = (uint)setting.CurrentValue;

                return new NvidiaProfileSettingAuditItem(
                    definition,
                    NvidiaProfileAuditStatus.Present,
                    rawValue,
                    definition.FormatFriendlyValue(rawValue),
                    "Present in resolved application profile.");
            }
            catch
            {
                return new NvidiaProfileSettingAuditItem(
                    definition,
                    NvidiaProfileAuditStatus.NotPresent,
                    null,
                    string.Empty,
                    "Setting is not present in the resolved application profile.");
            }
        }

        private static bool TryReadProfileSetting(DriverSettingsProfile profile, uint settingId, out uint rawValue)
        {
            try
            {
                var setting = profile.GetSetting(settingId);
                rawValue = (uint)setting.CurrentValue;
                return true;
            }
            catch
            {
                rawValue = 0;
                return false;
            }
        }

        private static string NormalizeBackupTarget(string applicationExePath) =>
            applicationExePath.Trim().ToLowerInvariant();
    }
}
