using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using LightCrosshair.Contracts;
using LightCrosshair.Core;
using Xunit;

namespace LightCrosshair.Tests;

public class UpdateServiceTests
{
    private static readonly byte[] Installer = Encoding.ASCII.GetBytes("not really an installer");
    private static readonly string Sha256 = Convert.ToHexString(SHA256.HashData(Installer)).ToLowerInvariant();

    [Fact]
    public async Task ANewReleaseIsAnnouncedOnce()
    {
        var feed = new Feed();
        var updates = feed.Service();
        await updates.AutoCheckAsync(true);

        Assert.Equal(UpdateState.Available, updates.Info.State);
        Assert.Equal("9.0.0", updates.PendingNotification(null));
        Assert.Null(updates.PendingNotification("9.0.0"));
        Assert.Equal("9.0.0", updates.PendingNotification("8.0.0"));
    }

    [Theory]
    [InlineData(false, false)] // switch off
    [InlineData(true, true)]   // Store build
    public async Task NoRequestWhenSwitchedOffOrFromTheStore(bool enabled, bool store)
    {
        var feed = new Feed();
        var updates = feed.Service(store: store);
        await updates.AutoCheckAsync(enabled);
        if (store) { await updates.CheckAsync(manual: true); await updates.InstallAsync(); }

        Assert.Empty(feed.Requests);
        Assert.Null(updates.Available);
    }

    [Fact]
    public async Task TheVerifiedInstallerIsRun()
    {
        var feed = new Feed();
        var updates = feed.Service();
        var states = new List<UpdateState>();
        updates.Changed += () => states.Add(updates.Info.State);
        await updates.CheckAsync(manual: true);
        await updates.InstallAsync();

        Assert.Equal(Installer, feed.Launched);
        Assert.Contains(UpdateState.Installing, states);
        Assert.False(File.Exists(feed.LaunchedPath));
    }

    [Fact]
    public async Task AWrongHashRunsNothing()
    {
        var feed = new Feed { Digest = "sha256:" + new string('0', 64) };
        var updates = feed.Service();
        await updates.CheckAsync(manual: true);
        await updates.InstallAsync();

        Assert.Null(feed.LaunchedPath);
        Assert.Equal(UpdateState.InstallFailed, updates.Info.State);
    }

    [Theory]
    [InlineData(null, "https://github.com/PrimeBuild-pc/LightCrosshair/releases/download/v9.0.0/LightCrosshair-Setup-9.0.0.exe")]
    [InlineData("sha256:abc", "https://example.com/LightCrosshair-Setup-9.0.0.exe")]
    public async Task AnInstallerThatCannotBeTrustedIsNeverDownloaded(string? digest, string url)
    {
        var feed = new Feed { Digest = digest, Url = url };
        var updates = feed.Service();
        await updates.CheckAsync(manual: true);
        await updates.InstallAsync();

        Assert.Equal(UpdateAction.OpenPage, updates.Info.Action);
        Assert.Single(feed.Requests);
        Assert.Null(feed.LaunchedPath);
    }

    [Theory]
    [InlineData(UpdateAction.OpenPage)]
    [InlineData(UpdateAction.Command)]
    public async Task OtherChannelsNeverDownload(UpdateAction action)
    {
        var feed = new Feed();
        var updates = feed.Service(action);
        await updates.CheckAsync(manual: true);
        await updates.InstallAsync();

        Assert.Equal(action, updates.Info.Action);
        Assert.Single(feed.Requests);
    }

    [Theory]
    [InlineData(@"C:\Program Files\LightCrosshair\", @"C:\Program Files\LightCrosshair", false, Architecture.X64, UpdateAction.Install)]
    [InlineData(@"C:\Program Files\LightCrosshair\", @"C:\Program Files\LightCrosshair\", true, Architecture.X64, UpdateAction.Command)]
    [InlineData(@"D:\portable\LightCrosshair\", @"C:\Program Files\LightCrosshair\", false, Architecture.X64, UpdateAction.OpenPage)]
    [InlineData(@"C:\Program Files\LightCrosshair\", null, true, Architecture.X64, UpdateAction.OpenPage)]
    [InlineData(@"C:\Program Files\LightCrosshair\", @"C:\Program Files\LightCrosshair\", false, Architecture.Arm64, UpdateAction.OpenPage)]
    public void TheChannelDecidesHowToUpdate(string baseDirectory, string? innoLocation, bool chocolatey, Architecture architecture, UpdateAction expected)
        => Assert.Equal(expected, UpdateService.Channel(baseDirectory, innoLocation, chocolatey, architecture));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OnlyAManualCheckReportsAFailure(bool manual)
    {
        var feed = new Feed { Status = HttpStatusCode.Forbidden };
        var updates = feed.Service();
        await updates.CheckAsync(manual);

        Assert.Equal(manual ? UpdateState.CheckFailed : UpdateState.Idle, updates.Info.State);
    }

    [Theory]
    [InlineData("v2.2.0", UpdateState.UpToDate)]
    [InlineData("v2.1.0", UpdateState.LocalNewer)]
    [InlineData("latest", UpdateState.CheckFailed)]
    public async Task AManualCheckExplainsItsResult(string tag, UpdateState expected)
    {
        var updates = new Feed { Tag = tag }.Service();
        await updates.CheckAsync(manual: true);

        Assert.Equal(expected, updates.Info.State);
        Assert.Null(updates.Available);
    }

    [Theory]
    [InlineData("v1.2.3", "1.2.3")]
    [InlineData("V1.2.3-beta", "1.2.3")]
    [InlineData("1.2.3+build", "1.2.3")]
    [InlineData("1.2.3 extra", "1.2.3")]
    [InlineData("1.2", "1.2.0")]
    public void ReleaseTagsAreNormalized(string tag, string expected)
    {
        Assert.True(UpdateService.TryParseVersion(tag, out var version));
        Assert.Equal(expected, version.ToString());
    }

    private sealed class Feed : HttpMessageHandler
    {
        public string Tag { get; init; } = "v9.0.0";
        public string? Digest { get; init; } = "sha256:" + Sha256;
        public string Url { get; init; } = "https://github.com/PrimeBuild-pc/LightCrosshair/releases/download/v9.0.0/LightCrosshair-Setup-9.0.0.exe";
        public HttpStatusCode Status { get; init; } = HttpStatusCode.OK;
        public List<Uri> Requests { get; } = new();
        public string? LaunchedPath { get; private set; }
        public byte[]? Launched { get; private set; }

        public UpdateService Service(UpdateAction action = UpdateAction.Install, bool store = false) => new(
            new Version(2, 2, 0, 0), action, store, () => new Forward(this), path =>
            {
                LaunchedPath = path;
                Launched = ReadShared(path);
                // Stands in for the installer: any process that exits by itself.
                return Process.Start(new ProcessStartInfo("cmd.exe", "/c exit 0") { CreateNoWindow = true });
            });

        private static byte[] ReadShared(string path)
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            var copy = new MemoryStream();
            stream.CopyTo(copy);
            return copy.ToArray();
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request.RequestUri!);
            var content = request.RequestUri!.AbsoluteUri == UpdateService.ApiUrl
                ? new StringContent(JsonSerializer.Serialize(new
                {
                    tag_name = Tag,
                    assets = new[] { new { name = "LightCrosshair-Setup-9.0.0.exe", browser_download_url = Url, digest = Digest } }
                }))
                : (HttpContent)new ByteArrayContent(Installer);
            return Task.FromResult(new HttpResponseMessage(Status) { Content = content });
        }

        // HttpClient disposes its handler; the feed itself must survive every client.
        private sealed class Forward(Feed feed) : HttpMessageHandler
        {
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
                => feed.SendAsync(request, cancellationToken);
        }
    }
}
