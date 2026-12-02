using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MsrPlayer.Services;
using Velopack;
using Velopack.Logging;
using Velopack.Sources;
using Xunit;

namespace MsrPlayer.Tests;

public class FailoverUpdateSourceTests
{
    [Fact]
    public async Task GetReleaseFeed_PrimarySucceeds_DoesNotCallFallback()
    {
        var expected = CreateFeed();
        var primary = new StubUpdateSource(expected);
        var fallback = new StubUpdateSource(CreateFeed("1.0.1"));
        var source = new FailoverUpdateSource(primary, fallback);

        var actual = await source.GetReleaseFeed(new NullLogger(), "MsrPlayer", "win");

        Assert.Same(expected, actual);
        Assert.Equal(0, fallback.GetFeedCalls);
    }

    [Fact]
    public async Task GetReleaseFeed_PrimaryThrows_UsesFallback()
    {
        var expected = CreateFeed();
        var primary = new StubUpdateSource(CreateFeed()) { FeedException = new HttpRequestException("offline") };
        var fallback = new StubUpdateSource(expected);
        var source = new FailoverUpdateSource(primary, fallback);

        var actual = await source.GetReleaseFeed(new NullLogger(), "MsrPlayer", "win");

        Assert.Same(expected, actual);
        Assert.Equal(1, fallback.GetFeedCalls);
    }

    [Fact]
    public async Task GetReleaseFeed_PrimaryEmpty_UsesFallback()
    {
        var expected = CreateFeed();
        var primary = new StubUpdateSource(new VelopackAssetFeed());
        var fallback = new StubUpdateSource(expected);
        var source = new FailoverUpdateSource(primary, fallback);

        var actual = await source.GetReleaseFeed(new NullLogger(), "MsrPlayer", "win");

        Assert.Same(expected, actual);
        Assert.Equal(1, fallback.GetFeedCalls);
    }

    [Fact]
    public async Task DownloadReleaseEntry_PrimaryFails_DownloadsSameVersionFromFallback()
    {
        var asset = CreateFeed().Assets[0];
        var primary = new StubUpdateSource(CreateFeed()) { DownloadException = new HttpRequestException("offline") };
        var fallback = new StubUpdateSource(CreateFeed());
        var source = new FailoverUpdateSource(primary, fallback);
        var directory = Path.Combine(Path.GetTempPath(), "msrplayer-failover-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, "update.nupkg");
        try
        {
            await source.GetReleaseFeed(new NullLogger(), "MsrPlayer", "win");
            await source.DownloadReleaseEntry(
                new NullLogger(), asset, path, _ => { }, TestContext.Current.CancellationToken);

            Assert.Equal("fallback", await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken));
            Assert.Equal(asset.Version, fallback.DownloadedVersions.Single());
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public async Task DownloadReleaseEntry_Cancelled_DoesNotRetryFallback()
    {
        var asset = CreateFeed().Assets[0];
        var primary = new StubUpdateSource(CreateFeed())
        {
            DownloadException = new OperationCanceledException()
        };
        var fallback = new StubUpdateSource(CreateFeed());
        var source = new FailoverUpdateSource(primary, fallback);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            source.DownloadReleaseEntry(
                new NullLogger(), asset, "unused.nupkg", _ => { }, TestContext.Current.CancellationToken));
        Assert.Equal(0, fallback.DownloadCalls);
    }

    private static VelopackAssetFeed CreateFeed(string version = "1.0.0")
    {
        return new VelopackAssetFeed
        {
            Assets =
            [
                new VelopackAsset
                {
                    PackageId = "MsrPlayer",
                    Version = SemanticVersion.Parse(version),
                    Type = VelopackAssetType.Full,
                    FileName = $"MsrPlayer-{version}-full.nupkg",
                    SHA1 = new string('a', 40),
                    SHA256 = new string('b', 64),
                    Size = 8
                }
            ]
        };
    }

    private sealed class StubUpdateSource : IUpdateSource
    {
        private readonly VelopackAssetFeed _feed;

        public StubUpdateSource(VelopackAssetFeed feed)
        {
            _feed = feed;
        }

        public int GetFeedCalls { get; private set; }
        public int DownloadCalls { get; private set; }
        public List<SemanticVersion> DownloadedVersions { get; } = [];
        public Exception? FeedException { get; set; }
        public Exception? DownloadException { get; set; }

        public Task<VelopackAssetFeed> GetReleaseFeed(
            IVelopackLogger logger,
            string? appId,
            string channel,
            Guid? stagingId = null,
            VelopackAsset? latestLocalRelease = null)
        {
            GetFeedCalls++;
            return FeedException == null ? Task.FromResult(_feed) : Task.FromException<VelopackAssetFeed>(FeedException);
        }

        public Task DownloadReleaseEntry(
            IVelopackLogger logger,
            VelopackAsset releaseEntry,
            string localFile,
            Action<int> progress,
            CancellationToken cancelToken)
        {
            DownloadCalls++;
            if (DownloadException != null)
            {
                return Task.FromException(DownloadException);
            }

            DownloadedVersions.Add(releaseEntry.Version);
            File.WriteAllText(localFile, "fallback");
            progress(100);
            return Task.CompletedTask;
        }
    }

    private sealed class NullLogger : IVelopackLogger
    {
        public void Log(VelopackLogLevel logLevel, string? message, Exception? exception)
        {
        }
    }
}
