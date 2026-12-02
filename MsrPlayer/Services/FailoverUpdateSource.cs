using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Velopack;
using Velopack.Logging;
using Velopack.Sources;

namespace MsrPlayer.Services;

/// <summary>
/// Uses GitHub as the primary update source and an optional static source as a fallback.
/// </summary>
public sealed class FailoverUpdateSource : IUpdateSource
{
    private readonly IUpdateSource _primary;
    private readonly IUpdateSource? _fallback;
    private readonly object _sync = new();
    private VelopackAssetFeed? _fallbackFeed;
    private string? _appId;
    private string? _channel;
    private Guid? _stagingId;
    private VelopackAsset? _latestLocalRelease;

    public FailoverUpdateSource(IUpdateSource primary, IUpdateSource? fallback = null)
    {
        _primary = primary ?? throw new ArgumentNullException(nameof(primary));
        _fallback = fallback;
    }

    public async Task<VelopackAssetFeed> GetReleaseFeed(
        IVelopackLogger logger,
        string? appId,
        string channel,
        Guid? stagingId = null,
        VelopackAsset? latestLocalRelease = null)
    {
        lock (_sync)
        {
            _appId = appId;
            _channel = channel;
            _stagingId = stagingId;
            _latestLocalRelease = latestLocalRelease;
            _fallbackFeed = null;
        }

        Exception? primaryError = null;
        try
        {
            var feed = await _primary.GetReleaseFeed(logger, appId, channel, stagingId, latestLocalRelease)
                .ConfigureAwait(false);
            if (feed.Assets.Length > 0)
            {
                return feed;
            }

            logger.Log(VelopackLogLevel.Warning, "Primary update source returned no releases.", null);
        }
        catch (Exception ex)
        {
            primaryError = ex;
            logger.Log(VelopackLogLevel.Warning, "Primary update source failed.", ex);
        }

        if (_fallback == null)
        {
            if (primaryError != null)
            {
                throw primaryError;
            }

            return new VelopackAssetFeed();
        }

        var fallbackFeed = await _fallback.GetReleaseFeed(logger, appId, channel, stagingId, latestLocalRelease)
            .ConfigureAwait(false);
        lock (_sync)
        {
            _fallbackFeed = fallbackFeed;
        }

        return fallbackFeed;
    }

    public async Task DownloadReleaseEntry(
        IVelopackLogger logger,
        VelopackAsset releaseEntry,
        string localFile,
        Action<int> progress,
        CancellationToken cancelToken)
    {
        try
        {
            await _primary.DownloadReleaseEntry(logger, releaseEntry, localFile, progress, cancelToken)
                .ConfigureAwait(false);
            return;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex) when (!cancelToken.IsCancellationRequested)
        {
            logger.Log(VelopackLogLevel.Warning,
                $"Primary download failed for {releaseEntry.FileName}; trying fallback update source.", ex);
        }

        cancelToken.ThrowIfCancellationRequested();
        if (_fallback == null)
        {
            throw new InvalidOperationException("The primary update download failed and no fallback source is configured.");
        }

        TryDeletePartialFile(localFile);
        var fallbackEntry = await ResolveFallbackEntryAsync(logger, releaseEntry).ConfigureAwait(false);
        await _fallback.DownloadReleaseEntry(logger, fallbackEntry, localFile, progress, cancelToken)
            .ConfigureAwait(false);
        cancelToken.ThrowIfCancellationRequested();
    }

    private async Task<VelopackAsset> ResolveFallbackEntryAsync(
        IVelopackLogger logger,
        VelopackAsset releaseEntry)
    {
        VelopackAssetFeed feed;
        lock (_sync)
        {
            feed = _fallbackFeed ?? new VelopackAssetFeed();
        }

        if (feed.Assets.Length == 0)
        {
            feed = await _fallback!.GetReleaseFeed(logger, _appId, _channel ?? "win", _stagingId, _latestLocalRelease)
                .ConfigureAwait(false);
            lock (_sync)
            {
                _fallbackFeed = feed;
            }
        }

        var match = feed.Assets.FirstOrDefault(asset =>
            string.Equals(asset.PackageId, releaseEntry.PackageId, StringComparison.OrdinalIgnoreCase) &&
            asset.Version == releaseEntry.Version &&
            asset.Type == releaseEntry.Type &&
            string.Equals(asset.FileName, releaseEntry.FileName, StringComparison.OrdinalIgnoreCase));

        match ??= feed.Assets.FirstOrDefault(asset =>
            string.Equals(asset.PackageId, releaseEntry.PackageId, StringComparison.OrdinalIgnoreCase) &&
            asset.Version == releaseEntry.Version &&
            asset.Type == releaseEntry.Type);

        return match ?? throw new InvalidOperationException(
            $"Fallback update source does not contain {releaseEntry.PackageId} {releaseEntry.Version} ({releaseEntry.Type}).");
    }

    private static void TryDeletePartialFile(string localFile)
    {
        try
        {
            if (File.Exists(localFile))
            {
                File.Delete(localFile);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The fallback downloader can overwrite the partial file.
        }
    }
}
