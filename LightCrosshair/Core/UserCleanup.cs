using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using LightCrosshair.Contracts;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace LightCrosshair.Core;

internal static class UserCleanup
{
    internal const string Title = "Remove LightCrosshair data and exit";
    private static readonly string[] LegacyNames = ["crosshair_settings.json", "current_state.json", "prefs.json", "profiles.json"];
    private const string Marker = "colors-applied.json";
    private static readonly Regex BackupName = new(@"\Astore-[0-9]{8}-[0-9]{6}-[0-9]{7}\.json\z", RegexOptions.CultureInvariant);
    private static readonly Regex CorruptName = new(@"\Astore\.corrupt-[0-9]{8}-[0-9]{6}-[0-9a-f]{32}\.json\z", RegexOptions.CultureInvariant);
    private static readonly Regex ImageName = new(@"\A[0-9a-f]{32}\.png\z", RegexOptions.CultureInvariant);

    private static bool UsesTestStorage =>
        Program.ScopedDataRoot.Value is not null ||
        Environment.GetEnvironmentVariable("LIGHTCROSSHAIR_DATA_ROOT") is not null ||
        Environment.GetEnvironmentVariable("LIGHTCROSSHAIR_TEST_INSTANCE") is not null;

    internal static bool Confirm()
    {
        if (UsesTestStorage)
        {
            ShowNotice("Cleanup is unavailable with a custom data root.");
            return false;
        }
        return ShowNotice(
            "Remove the saved settings, profiles, managed images, backups and logs for this Windows account? " +
            "Installer and portable copies can share these files. Close all other copies before continuing. " +
            "Export any crosshairs you want to keep. After cleanup you can uninstall the app or remove the portable program files.",
            confirm: true);
    }

    internal static bool ShowNotice(string message, bool confirm = false)
    {
        using var dialog = new Form
        {
            Text = Title, StartPosition = FormStartPosition.CenterScreen,
            FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false,
            AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new(16)
        };
        var content = new FlowLayoutPanel
        {
            AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.TopDown, WrapContents = false
        };
        content.Controls.Add(new TextBox
        {
            Text = message, ReadOnly = true, Multiline = true, WordWrap = true, ScrollBars = ScrollBars.Vertical,
            Size = new(420, 120), AccessibleName = "Cleanup details"
        });
        var buttons = new FlowLayoutPanel { AutoSize = true };
        var cancel = new Button { Text = confirm ? "Cancel" : "OK", DialogResult = DialogResult.Cancel, AutoSize = true };
        buttons.Controls.Add(cancel);
        if (confirm)
            buttons.Controls.Add(new Button { Text = "Remove data", DialogResult = DialogResult.Yes, AutoSize = true });
        content.Controls.Add(buttons);
        dialog.Controls.Add(content);
        dialog.AcceptButton = cancel;
        dialog.CancelButton = cancel;
        dialog.ActiveControl = cancel;
        return dialog.ShowDialog() == DialogResult.Yes;
    }

    internal static int RunInteractive()
    {
        try
        {
            using var ui = new Mutex(false, @"Local\LightCrosshair.UI");
            try
            {
                if (!ui.WaitOne(TimeSpan.FromSeconds(5)))
                    throw new IOException("The LightCrosshair settings window is still running. Close it and retry.");
            }
            catch (AbandonedMutexException) { }
            try
            {
                EnsureStopped();
                EnsureNoOtherInstaller();
                if (UsesTestStorage)
                    throw new InvalidOperationException("Cleanup is unavailable with a custom data root.");
                string root = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                if (string.IsNullOrEmpty(root)) throw new IOException("Windows did not return a roaming app data path.");
                string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                if (string.IsNullOrEmpty(local)) throw new IOException("Windows did not return a local app data path.");
                var failures = RemoveData(Path.Combine(root, "LightCrosshair"),
                    path => new ColorSession(path).RecoverAsync().GetAwaiter().GetResult(), RemoveStartup,
                    Path.Combine(local, "LightCrosshair"));
                if (failures.Count != 0) throw new IOException(string.Join(Environment.NewLine, failures));
            }
            finally { ui.ReleaseMutex(); }
            ShowNotice("Cleanup finished. You can now uninstall LightCrosshair or remove the portable program files.");
            return 0;
        }
        catch (Exception ex)
        {
            ShowNotice($"Cleanup stopped or left files behind. Keep LightCrosshair installed so you can retry.\r\n\r\n{ex.Message}");
            return 1;
        }
    }

    private static void EnsureStopped()
    {
        foreach (string name in new[] { "LightCrosshair", "LightCrosshair.UI" })
        {
            var processes = Process.GetProcessesByName(name);
            try
            {
                if (processes.Any(process => process.Id != Environment.ProcessId && !process.HasExited))
                    throw new IOException("Another LightCrosshair process is running. Exit it and retry.");
            }
            finally
            {
                foreach (var process in processes) process.Dispose();
            }
        }
    }

    private static void EnsureNoOtherInstaller()
    {
        const string uninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\LightCrosshair_is1";
        foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
        {
            using var machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view);
            using var registration = machine.OpenSubKey(uninstallKey);
            if (registration is null) continue;
            if (registration.GetValue("InstallLocation") is string location &&
                Path.IsPathFullyQualified(location) &&
                string.Equals(Path.Combine(location, "LightCrosshair.exe"), Environment.ProcessPath, StringComparison.OrdinalIgnoreCase))
                continue;
            throw new IOException("Windows has a LightCrosshair installer registration for another location. Its shared saved data was kept.");
        }
    }

    private static void RemoveStartup()
    {
        if (AppPackage.IsPackaged)
        {
            // The package owns this StartupTask. A policy-controlled enabled task fails cleanup.
            if (Task.Run(() => StartupRegistration.ApplyAsync(false)).GetAwaiter().GetResult())
                throw new IOException("Windows kept the LightCrosshair startup task enabled.");
        }
        else
        {
            StartupRegistration.RemoveOwnedRunValue();
        }
    }

    // The caller supplies the default profile root in production. Tests use a temporary fixture.
    internal static IReadOnlyList<string> RemoveData(string root, Action<string> restoreColors, Action removeStartup, string? localRoot = null)
    {
        string v2 = Path.Combine(root, "v2");
        string marker = Path.Combine(v2, Marker);
        string temporaryMarker = marker + ".tmp";
        WithPlain(temporaryMarker, directory: false, () =>
            throw new IOException($"An unfinished color recovery file remains at {temporaryMarker}. Keep it for recovery."));
        WithPlain(marker, directory: false, () =>
        {
            // Recovery owns marker removal. Validate its possible log targets before it runs.
            foreach (string log in new[] { "core.log", "core.log.1", "core.log.2" })
                WithPlain(Path.Combine(v2, "logs", log), directory: false, () => { });
            restoreColors(v2);
            if (IsPlain(marker, directory: false))
                throw new IOException($"Display color restoration could not be verified. Recovery data remains at {marker}.");
        });
        string store = Path.Combine(v2, "store.json");
        WithPlain(store, directory: false, () =>
        {
            var document = JsonSerializer.Deserialize<StoreDocument>(File.ReadAllText(store), ContractJson.Options)
                ?? throw new InvalidDataException($"Unable to inspect driver settings in {store}.");
            if (document.GameProfiles.Any(profile => profile.NvidiaFpsCap.HasValue))
                throw new IOException("Restore any NVIDIA driver FPS caps you changed before removing this data.");
        });

        removeStartup();
        var failures = new List<string>();
        foreach (string name in LegacyNames)
        {
            RemoveFile(Path.Combine(root, name));
            RemoveFile(Path.Combine(root, name + ".tmp"));
        }
        foreach (string suffix in new[] { ".bak1", ".bak2", ".bak3" })
            RemoveFile(Path.Combine(root, "profiles.json" + suffix));
        string legacyProfiles = Path.Combine(root, "Profiles");
        Attempt(legacyProfiles, () => WithPlain(legacyProfiles, directory: true, () =>
        {
            if (Directory.EnumerateFileSystemEntries(legacyProfiles).Any())
                throw new IOException("Legacy individual profile files have user-chosen names and need manual review.");
        }));
        if (localRoot is not null)
        {
            string legacyLogs = Path.Combine(localRoot, "logs");
            foreach (string name in new[] { "debug.log", "debug.log.1", "error.log", "error.log.1" })
                RemoveFile(Path.Combine(legacyLogs, name));
            RemoveEmptyDirectory(legacyLogs);
            RemoveEmptyDirectory(localRoot);
        }
        foreach (string name in new[] { "store.json", "store.json.tmp", "ui-placement.json" })
            RemoveFile(Path.Combine(v2, name));
        string logs = Path.Combine(v2, "logs");
        foreach (string name in new[] { "core.log", "core.log.1", "core.log.2" })
            RemoveFile(Path.Combine(logs, name));
        RemoveMatching(v2, CorruptName);
        string images = Path.Combine(v2, "images");
        RemoveMatching(images, ImageName);
        string backups = Path.Combine(v2, "backups");
        RemoveMatching(backups, BackupName);
        string migration = Path.Combine(backups, "migration");
        foreach (string name in LegacyNames)
            RemoveFile(Path.Combine(migration, name));

        foreach (string directory in new[] { logs, images, migration, backups, v2, legacyProfiles, root })
            RemoveEmptyDirectory(directory);
        return failures;

        void RemoveEmptyDirectory(string directory) => Attempt(directory, () =>
            WithPlain(directory, directory: true, () =>
            {
                if (!Directory.EnumerateFileSystemEntries(directory).Any()) Directory.Delete(directory);
            }));

        void RemoveFile(string path) => Attempt(path, () => WithPlain(path, directory: false, () => File.Delete(path)));

        void RemoveMatching(string directory, Regex pattern) => Attempt(directory, () =>
            WithPlain(directory, directory: true, () =>
            {
                foreach (string path in Directory.EnumerateFileSystemEntries(directory))
                    if (pattern.IsMatch(Path.GetFileName(path))) RemoveFile(path);
            }));

        void Attempt(string path, Action action)
        {
            try { action(); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                failures.Add($"{path}: {ex.Message}");
            }
        }
    }

    private static void WithPlain(string path, bool directory, Action action)
    {
        string? parent = Path.GetDirectoryName(path);
        if (parent is null)
        {
            if (IsPlain(path, directory)) action();
            return;
        }

        WithPlain(parent, directory: true, () =>
        {
            // Deny deletion sharing on each ancestor while accessing its descendants.
            // OPEN_REPARSE_POINT lets us reject a replacement link without opening its target.
            const uint readAttributes = 0x80;
            const uint shareReadWrite = 3;
            const uint openExisting = 3;
            const uint openReparseDirectory = 0x02200000;
            using var handle = CreateFileW(parent, readAttributes, shareReadWrite, IntPtr.Zero,
                openExisting, openReparseDirectory, IntPtr.Zero);
            if (handle.IsInvalid)
                throw new IOException($"Unable to protect {parent} while accessing {path}.", new Win32Exception());
            if (IsPlain(parent, directory: true) && IsPlain(path, directory)) action();
        });
    }

    [DllImport("kernel32.dll", ExactSpelling = true, CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFileW(string path, uint access, uint share, IntPtr security,
        uint disposition, uint flags, IntPtr template);

    private static bool IsPlain(string path, bool directory)
    {
        FileAttributes attributes;
        try { attributes = File.GetAttributes(path); }
        catch (FileNotFoundException) { return false; }
        catch (DirectoryNotFoundException) { return false; }
        if ((attributes & FileAttributes.ReparsePoint) != 0)
            throw new IOException($"Refused to traverse or remove a reparse point at {path}.");
        if (((attributes & FileAttributes.Directory) != 0) != directory)
            throw new IOException($"Unexpected filesystem entry at {path}.");
        return true;
    }
}
