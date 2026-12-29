using System.Diagnostics;
using System.Net.Http.Json;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json.Serialization;
using LightCrosshair.Contracts;
using Microsoft.Win32;

namespace LightCrosshair.Core;

/// <summary>
/// The only network access of the app: reads the latest GitHub release and, when the
/// user asks, downloads its installer, verifies it and runs it. Call from one thread.
/// </summary>
internal sealed class UpdateService
{
    internal const string ApiUrl = "https://api.github.com/repos/PrimeBuild-pc/LightCrosshair/releases/latest";
    private const string DownloadPrefix = "https://github.com/PrimeBuild-pc/LightCrosshair/releases/download/";
    internal const string InstallerArguments = "/SILENT /SP- /NORESTART /RELAUNCH=1";

    private sealed record Release(string Version, string? InstallerUrl, string? Sha256);

    private readonly Version _current;
    private readonly UpdateAction _action;
    private readonly bool _store;
    private readonly Func<HttpMessageHandler> _handler;
    private readonly Func<string, Process?> _launch;
    private Release? _release;
    private bool _busy;

    public UpdateService(Version current, UpdateAction action, bool store,
        Func<HttpMessageHandler>? handler = null, Func<string, Process?>? launch = null)
    {
        _current = new Version(current.Major, current.Minor, Math.Max(current.Build, 0));
        _action = action;
        _store = store;
        _handler = handler ?? (() => new HttpClientHandler());
        _launch = launch ?? (path => Process.Start(new ProcessStartInfo(path, InstallerArguments) { UseShellExecute = true }));
    }

    public UpdateInfo Info { get; private set; } = new();
    public event Action? Changed;

    /// <summary>Version of a known newer release, or null.</summary>
    public string? Available => _release?.Version;

    /// <summary>The version to announce, or null when it was already announced.</summary>
    public string? PendingNotification(string? lastNotified) => Available == lastNotified ? null : Available;

    /// <summary>The scheduled check: does nothing, not even a request, when the switch is off.</summary>
    public Task AutoCheckAsync(bool enabled) => enabled ? CheckAsync(manual: false) : Task.CompletedTask;

    /// <summary>A scheduled check is silent: it only publishes when a newer version exists.</summary>
    public async Task CheckAsync(bool manual)
    {
        if (_store || _busy) return;
        _busy = true;
        try
        {
            if (manual) Set(UpdateState.Checking, Available);
            using var client = Client(TimeSpan.FromSeconds(8));
            var dto = await client.GetFromJsonAsync<ReleaseDto>(ApiUrl);
            if (!TryParseVersion(dto?.TagName, out var latest)) throw new InvalidDataException("Release without a version.");
            string version = latest.ToString(3);
            if (latest > _current)
            {
                var installer = dto!.Assets?.FirstOrDefault(a => a.Name == $"LightCrosshair-Setup-{version}.exe");
                _release = new(version,
                    installer?.Url?.StartsWith(DownloadPrefix, StringComparison.Ordinal) == true ? installer.Url : null,
                    installer?.Digest?.StartsWith("sha256:", StringComparison.Ordinal) == true ? installer.Digest[7..] : null);
                Set(UpdateState.Available, version);
            }
            else
            {
                _release = null;
                if (manual) Set(latest == _current ? UpdateState.UpToDate : UpdateState.LocalNewer, version);
                else if (Info.State != UpdateState.Idle) Set(UpdateState.Idle, null);
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or System.Text.Json.JsonException or InvalidDataException or NotSupportedException)
        {
            if (manual) Set(UpdateState.CheckFailed, Available);
        }
        finally { _busy = false; }
    }

    /// <summary>Downloads the installer and runs it only if its SHA-256 matches the release asset.</summary>
    public async Task InstallAsync()
    {
        if (_store || _busy || _release is not { } release || Action(release) != UpdateAction.Install) return;
        _busy = true;
        string? directory = null;
        try
        {
            Set(UpdateState.Downloading, release.Version);
            directory = Directory.CreateTempSubdirectory("LightCrosshair-update-").FullName;
            string path = Path.Combine(directory, $"LightCrosshair-Setup-{release.Version}.exe");
            // HttpClient.Timeout stops at the headers: the token also bounds the body.
            using (var deadline = new CancellationTokenSource(TimeSpan.FromMinutes(10)))
            using (var client = Client(Timeout.InfiniteTimeSpan))
            await using (var file = File.Create(path))
            await using (var source = await client.GetStreamAsync(release.InstallerUrl, deadline.Token))
                await source.CopyToAsync(file, deadline.Token);
            // Held without write sharing until the installer exits, so the verified file is the one that runs.
            await using var verified = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (!Convert.ToHexString(await SHA256.HashDataAsync(verified)).Equals(release.Sha256, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Installer hash mismatch.");
            Set(UpdateState.Installing, release.Version);
            using var process = _launch(path) ?? throw new InvalidOperationException("Installer did not start.");
            // A successful installer closes this Core before exiting.
            await process.WaitForExitAsync();
            Set(process.ExitCode == 0 ? UpdateState.Available : UpdateState.InstallFailed, release.Version);
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or IOException or UnauthorizedAccessException or InvalidOperationException or InvalidDataException or System.ComponentModel.Win32Exception)
        {
            Program.LogError(ex, "Update");
            Set(UpdateState.InstallFailed, release.Version);
        }
        finally
        {
            _busy = false;
            try { if (directory is not null) Directory.Delete(directory, true); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
    }

    // A release without a verifiable installer can only be downloaded by hand.
    private UpdateAction Action(Release release) =>
        _action == UpdateAction.Install && (release.InstallerUrl is null || release.Sha256 is null) ? UpdateAction.OpenPage : _action;

    private void Set(UpdateState state, string? version)
    {
        Info = new() { State = state, Version = version, Action = _release is { } release ? Action(release) : _action };
        Changed?.Invoke();
    }

    private HttpClient Client(TimeSpan timeout)
    {
        var client = new HttpClient(_handler()) { Timeout = timeout };
        client.DefaultRequestHeaders.UserAgent.ParseAdd($"LightCrosshair/{_current.ToString(3)}");
        return client;
    }

    internal static bool TryParseVersion(string? tag, out Version version)
    {
        string text = (tag ?? "").Trim().TrimStart('v', 'V');
        int end = text.IndexOfAny(['-', '+', ' ']);
        if (end >= 0) text = text[..end];
        bool parsed = Version.TryParse(text, out var value);
        version = parsed ? new Version(value!.Major, value.Minor, Math.Max(value.Build, 0)) : new Version(0, 0, 0);
        return parsed;
    }

    /// <summary>
    /// Only the x64 Inno installation can be replaced in place. Chocolatey runs the same
    /// installer but keeps its own version record, so it must do the upgrade itself.
    /// winget reads the installer's own uninstall entry and stays in step.
    /// </summary>
    internal static UpdateAction Channel(string baseDirectory, string? innoLocation, bool chocolatey, Architecture architecture)
    {
        static string Normalize(string path) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        if (architecture != Architecture.X64 || string.IsNullOrWhiteSpace(innoLocation) ||
            !Normalize(baseDirectory).Equals(Normalize(innoLocation), StringComparison.OrdinalIgnoreCase)) return UpdateAction.OpenPage;
        return chocolatey ? UpdateAction.Command : UpdateAction.Install;
    }

    internal static UpdateAction DetectChannel()
    {
        static string? Location(RegistryHive hive)
        {
            using var root = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
            using var key = root.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\LightCrosshair_is1");
            return key?.GetValue("InstallLocation") as string;
        }
        string chocolatey = Environment.GetEnvironmentVariable("ChocolateyInstall")
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "chocolatey");
        bool managed = Directory.Exists(Path.Combine(chocolatey, "lib", "lightcrosshair"));
        // Installed per user by default; machine-wide with /ALLUSERS and up to 2.1.0.
        var user = Channel(AppContext.BaseDirectory, Location(RegistryHive.CurrentUser), managed, RuntimeInformation.ProcessArchitecture);
        return user != UpdateAction.OpenPage ? user
            : Channel(AppContext.BaseDirectory, Location(RegistryHive.LocalMachine), managed, RuntimeInformation.ProcessArchitecture);
    }

    private sealed class ReleaseDto
    {
        [JsonPropertyName("tag_name")] public string? TagName { get; set; }
        [JsonPropertyName("assets")] public List<AssetDto>? Assets { get; set; }
    }

    private sealed class AssetDto
    {
        [JsonPropertyName("name")] public string? Name { get; set; }
        [JsonPropertyName("browser_download_url")] public string? Url { get; set; }
        [JsonPropertyName("digest")] public string? Digest { get; set; }
    }
}
