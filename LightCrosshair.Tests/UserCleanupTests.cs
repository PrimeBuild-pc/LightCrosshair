using System;
using System.Diagnostics;
using System.IO;
using LightCrosshair.Core;
using Xunit;

namespace LightCrosshair.Tests;

public sealed class UserCleanupTests : IDisposable
{
    private readonly string _fixture = Path.Combine(Path.GetTempPath(), "lc-cleanup-" + Guid.NewGuid().ToString("N"));
    private string Root => Path.Combine(_fixture, "Roaming", "LightCrosshair");
    private string Local => Path.Combine(_fixture, "Local", "LightCrosshair");

    [Fact]
    public void RemovesOnlyKnownFilesAndCanBeRetried()
    {
        string[] owned =
        [
            "profiles.json.bak3", "current_state.json.tmp", "v2/store.json",
            "v2/store.corrupt-20261208-120000-0123456789abcdef0123456789abcdef.json",
            "v2/backups/store-20261208-120000-1234567.json", "v2/backups/migration/prefs.json",
            "v2/images/0123456789abcdef0123456789abcdef.png", "v2/logs/core.log.2"
        ];
        foreach (string name in owned) Write(Root, name, name == "v2/store.json" ? "{}" : "owned");
        string[] sentinels = ["export.lcx.json", "v2/unknown.txt", "v2/images/source.png", "v2/backups/store-not-a-backup.json"];
        foreach (string name in sentinels) Write(Root, name, "keep");
        Write(Local, "logs/error.log.1", "owned");
        Write(Local, "logs/other.log", "keep");

        for (int attempt = 0; attempt < 2; attempt++)
            Assert.Empty(UserCleanup.RemoveData(Root, _ => throw new Exception("No pending color recovery"), () => { }, Local));

        foreach (string name in owned) Assert.False(File.Exists(Path.Combine(Root, name)));
        foreach (string name in sentinels) Assert.Equal("keep", File.ReadAllText(Path.Combine(Root, name)));
        Assert.False(File.Exists(Path.Combine(Local, "logs/error.log.1")));
        Assert.Equal("keep", File.ReadAllText(Path.Combine(Local, "logs/other.log")));
    }

    [Fact]
    public void PendingRecoveryBlocksDeletionUntilRestorationRemovesTheMarker()
    {
        string marker = Write(Root, "v2/colors-applied.json", "recovery evidence");
        string settings = Write(Root, "prefs.json", "settings");
        int startupRemovals = 0;
        var error = Assert.Throws<IOException>(() => UserCleanup.RemoveData(Root, _ => { }, () => startupRemovals++));
        Assert.Contains("could not be verified", error.Message);
        Assert.True(File.Exists(settings));
        Assert.True(File.Exists(marker));
        Assert.Equal(0, startupRemovals);

        Assert.Empty(UserCleanup.RemoveData(Root, _ => File.Delete(marker), () => startupRemovals++));
        Assert.False(File.Exists(settings));
        Assert.False(Directory.Exists(Root));
        Assert.Equal(1, startupRemovals);
    }

    [Fact]
    public void UnfinishedRecoveryKeepsBothSnapshots()
    {
        string marker = Write(Root, "v2/colors-applied.json", "last complete snapshot");
        string pending = Write(Root, "v2/colors-applied.json.tmp", "unfinished snapshot");

        Assert.Throws<IOException>(() => UserCleanup.RemoveData(Root, _ => File.Delete(marker), () => { }));

        Assert.True(File.Exists(marker));
        Assert.True(File.Exists(pending));
    }

    [Fact]
    public void LockedFilesAreReportedAndCanBeRemovedAfterRelease()
    {
        string settings = Write(Root, "prefs.json", "locked");
        using (File.Open(settings, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            var failures = UserCleanup.RemoveData(Root, _ => { }, () => { });
            Assert.Contains(failures, failure => failure.Contains(settings));
            Assert.True(File.Exists(settings));
        }
        Assert.Empty(UserCleanup.RemoveData(Root, _ => { }, () => { }));
        Assert.False(File.Exists(settings));
    }

    [Fact]
    public void ReadOnlyFileIsReportedWithoutClearingItsAttributes()
    {
        string settings = Write(Root, "prefs.json", "read only");
        File.SetAttributes(settings, FileAttributes.ReadOnly);
        try
        {
            var failures = UserCleanup.RemoveData(Root, _ => { }, () => { });
            Assert.Contains(failures, failure => failure.Contains(settings));
            Assert.True((File.GetAttributes(settings) & FileAttributes.ReadOnly) != 0);
        }
        finally { File.SetAttributes(settings, FileAttributes.Normal); }
        Assert.Empty(UserCleanup.RemoveData(Root, _ => { }, () => { }));
    }

    [Fact]
    public void JunctionIsReportedAndItsTargetIsUntouched()
    {
        const string image = "0123456789abcdef0123456789abcdef.png";
        string target = Path.Combine(_fixture, "elsewhere");
        string sentinel = Write(target, image, "keep");
        string junction = Path.Combine(Root, "v2", "images");
        Directory.CreateDirectory(Path.GetDirectoryName(junction)!);
        using var command = Process.Start(new ProcessStartInfo(
            Path.Combine(Environment.SystemDirectory, "cmd.exe"), $"/d /c mklink /J \"{junction}\" \"{target}\"")
        {
            UseShellExecute = false,
            CreateNoWindow = true
        })!;
        Assert.True(command.WaitForExit(5000));
        Assert.Equal(0, command.ExitCode);
        try
        {
            var errors = UserCleanup.RemoveData(Root, _ => { }, () => { });
            Assert.Contains(errors, error => error.Contains("reparse point"));
            Assert.Equal("keep", File.ReadAllText(sentinel));
            Assert.True(Directory.Exists(junction));
        }
        finally { Directory.Delete(junction); }
    }

    [Theory]
    [InlineData("\"C:\\Apps\\LightCrosshair.exe\"", true)]
    [InlineData("\"c:\\apps\\LightCrosshair.exe\" --other", false)]
    [InlineData("\"D:\\Other\\LightCrosshair.exe\"", false)]
    public void RunCommandMustMatchTheCurrentExecutable(string command, bool owned) =>
        Assert.Equal(owned, StartupRegistration.OwnsRunCommand(command, @"C:\Apps\LightCrosshair.exe"));

    private static string Write(string root, string name, string text)
    {
        string path = Path.Combine(root, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
        return path;
    }

    public void Dispose()
    {
        if (Directory.Exists(_fixture)) Directory.Delete(_fixture, recursive: true);
    }
}
