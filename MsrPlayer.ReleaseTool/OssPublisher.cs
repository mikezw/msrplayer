using System.Net;
using System.Text;
using AlibabaCloud.OSS.V2;
using Velopack;
using OSS = AlibabaCloud.OSS.V2;

namespace MsrPlayer.ReleaseTool;

public sealed class OssPublisher
{
    internal static OSS.Client CreateClient(Options options, string accessKeyId, string accessKeySecret)
    {
        var configuration = new OSS.Configuration
        {
            Region = options.Region ?? InferRegion(options.Endpoint),
            Endpoint = NormalizeEndpoint(options.Endpoint),
            CredentialsProvider = new OSS.Credentials.StaticCredentialsProvider(accessKeyId, accessKeySecret),
            RetryMaxAttempts = 3,
            UsePathStyle = false
        };
        return new OSS.Client(configuration);
    }

    public async Task<IReadOnlyList<OssObjectInfo>> ListAsync(
        Options options,
        string accessKeyId,
        string accessKeySecret)
    {
        using var client = CreateClient(options, accessKeyId, accessKeySecret);
        return await ListObjectsAsync(client, options.Bucket, options.Prefix);
    }

    public async Task<OssVerificationResult> VerifyAsync(
        Options options,
        string accessKeyId,
        string accessKeySecret)
    {
        var normalizedVersion = ReleaseLayout.ToSemanticVersion(options.Version);
        var artifacts = ReleaseArtifactScanner.Scan(
            options.ArtifactDirectory, normalizedVersion, options.Prefix, options.UpdatesOnly);
        using var client = CreateClient(options, accessKeyId, accessKeySecret);
        var remoteObjects = await ListObjectsAsync(client, options.Bucket, options.Prefix);
        var remoteByKey = remoteObjects.ToDictionary(item => item.Key, StringComparer.OrdinalIgnoreCase);

        var result = new OssVerificationResult { ExpectedCount = artifacts.Count };
        foreach (var artifact in artifacts)
        {
            if (!remoteByKey.TryGetValue(artifact.ObjectKey, out var remoteObject))
            {
                result.Missing.Add(artifact.ObjectKey);
                continue;
            }

            if (artifact.Category == "Feed")
            {
                var remoteFeed = await DownloadStringIfExistsAsync(client, options.Bucket, artifact.ObjectKey);
                var localFeed = await File.ReadAllTextAsync(artifact.RelativePath);
                var expectedFeed = ReleaseFeedUtility.MergeAndRetain(
                    localFeed, remoteFeed, normalizedVersion, options.KeepVersions).FeedJson;
                if (remoteFeed == expectedFeed)
                {
                    result.MatchedCount++;
                }
                else
                {
                    result.FeedMismatch.Add(artifact.ObjectKey);
                }

                continue;
            }

            var expectedSize = new FileInfo(artifact.RelativePath).Length;
            if (remoteObject.Size != expectedSize)
            {
                result.SizeMismatch.Add(new OssSizeMismatch(artifact.ObjectKey, expectedSize, remoteObject.Size));
            }
            else
            {
                result.MatchedCount++;
            }
        }

        return result;
    }

    public async Task<ReleasePublishResult> PublishAsync(
        Options options,
        string accessKeyId,
        string accessKeySecret)
    {
        var normalizedVersion = ReleaseLayout.ToSemanticVersion(options.Version);
        var artifacts = ReleaseArtifactScanner.Scan(
            options.ArtifactDirectory, normalizedVersion, options.Prefix, options.UpdatesOnly);
        var publicBaseUrl = ResolvePublicBaseUrl(options);

        if (!Uri.TryCreate(publicBaseUrl, UriKind.Absolute, out var publicUri) ||
            publicUri.Scheme != Uri.UriSchemeHttps)
        {
            throw new ArgumentException("Public base URL must be an absolute HTTPS URL.", nameof(options));
        }

        using var client = CreateClient(options, accessKeyId, accessKeySecret);

        var result = new ReleasePublishResult
        {
            Version = normalizedVersion,
            Downloads = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase),
            Updates = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        };

        // Upload and validate every package before publishing either feed.
        foreach (var artifact in artifacts.Where(a => a.Category != "Feed"))
        {
            await UploadFileAsync(client, options.Bucket, artifact.ObjectKey, artifact.RelativePath,
                artifact.Category == "UpdatePackage" ? "public, max-age=31536000, immutable" : "no-cache");
            await VerifyUploadedFileAsync(client, options.Bucket, artifact.ObjectKey, artifact.RelativePath);
        }

        var channels = new[] { "win", "win-arm64" };
        var mergedFeeds = new Dictionary<string, ReleaseFeedMergeResult>(StringComparer.OrdinalIgnoreCase);
        var deletedVersions = new SortedSet<string>(Comparer<string>.Create((left, right) =>
            SemanticVersion.Parse(left).CompareTo(SemanticVersion.Parse(right))));

        foreach (var channel in channels)
        {
            var feedArtifact = artifacts.Single(a => a.Channel == channel && a.Category == "Feed");
            var remoteFeed = await DownloadStringIfExistsAsync(client, options.Bucket, feedArtifact.ObjectKey);
            var mergedFeed = ReleaseFeedUtility.MergeAndRetain(
                await File.ReadAllTextAsync(feedArtifact.RelativePath),
                remoteFeed,
                normalizedVersion,
                options.KeepVersions);
            mergedFeeds[channel] = mergedFeed;
            deletedVersions.UnionWith(mergedFeed.DeletedVersions);
        }

        // Publish feeds only after both architectures are complete.
        foreach (var channel in channels)
        {
            var feedArtifact = artifacts.Single(a => a.Channel == channel && a.Category == "Feed");
            await UploadTextAsync(client, options.Bucket, feedArtifact.ObjectKey, mergedFeeds[channel].FeedJson, "no-cache");
            var uploadedFeed = await DownloadStringIfExistsAsync(client, options.Bucket, feedArtifact.ObjectKey);
            if (uploadedFeed != mergedFeeds[channel].FeedJson)
            {
                throw new InvalidDataException($"Uploaded release feed verification failed for '{channel}'.");
            }
        }

        // Remove obsolete packages only after the new feeds are live.
        var retainedWinPackages = ReleaseManifest.GetRetainedPackageNames(mergedFeeds["win"].FeedJson)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var retainedArm64Packages = ReleaseManifest.GetRetainedPackageNames(mergedFeeds["win-arm64"].FeedJson)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        retainedWinPackages.UnionWith(retainedArm64Packages);
        await DeleteObsoleteUpdatePackagesAsync(client, options.Bucket,
            ReleaseLayout.GetUpdatePrefix(options.Prefix), retainedWinPackages);

        if (!options.UpdatesOnly)
        {
            await DeleteObsoleteDownloadsAsync(client, options.Bucket, options.Prefix, normalizedVersion,
                options.KeepVersions);
        }

        foreach (var channel in channels)
        {
            var feedArtifact = artifacts.Single(a => a.Channel == channel && a.Category == "Feed");
            result.Updates[channel] = ReleaseLayout.GetPublicUrl(publicBaseUrl, feedArtifact.ObjectKey, options.Prefix);
            foreach (var artifact in artifacts.Where(a => a.Channel == channel &&
                         a.Category is not ("Feed" or "UpdatePackage")))
            {
                result.Downloads.TryGetValue(artifact.Rid, out var downloads);
                downloads ??= new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                downloads[artifact.Category] = ReleaseLayout.GetPublicUrl(publicBaseUrl, artifact.ObjectKey, options.Prefix);
                result.Downloads[artifact.Rid] = downloads;
            }
        }

        result.DeletedVersions.AddRange(deletedVersions);

        if (!options.UpdatesOnly)
        {
            var manifest = ReleaseManifest.Create(normalizedVersion, publicBaseUrl, options.Prefix, artifacts);
            var manifestPath = Path.Combine(options.ArtifactDirectory, "manifest.json");
            await File.WriteAllTextAsync(manifestPath, manifest, new UTF8Encoding(false));
            result.ManifestPath = manifestPath;

            var manifestKey = ReleaseLayout.CombinePrefix(options.Prefix, "releases/manifest.json");
            await UploadTextAsync(client, options.Bucket, manifestKey, manifest, "no-cache");
        }

        return result;
    }

    private static async Task<IReadOnlyList<OssObjectInfo>> ListObjectsAsync(
        OSS.Client client,
        string bucket,
        string prefix)
    {
        var normalizedPrefix = ReleaseLayout.NormalizePrefix(prefix);
        var objectPrefix = string.IsNullOrEmpty(normalizedPrefix) ? string.Empty : normalizedPrefix + "/";
        var objects = new List<OssObjectInfo>();
        await foreach (var page in client.ListObjectsV2Paginator(new OSS.Models.ListObjectsV2Request
        {
            Bucket = bucket,
            Prefix = objectPrefix
        }).IterPageAsync())
        {
            foreach (var item in page.Contents ?? [])
            {
                if (item.Key == null)
                {
                    continue;
                }

                objects.Add(new OssObjectInfo(item.Key, item.Size ?? 0, item.LastModified));
            }
        }

        return objects.OrderBy(item => item.Key, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    private static async Task UploadFileAsync(
        OSS.Client client,
        string bucket,
        string key,
        string filePath,
        string cacheControl)
    {
        await using var stream = File.OpenRead(filePath);
        var request = new OSS.Models.PutObjectRequest
        {
            Bucket = bucket,
            Key = key,
            Body = stream,
            ContentType = GetContentType(filePath)
        };
        request.Headers["Cache-Control"] = cacheControl;
        await client.PutObjectAsync(request);
    }

    private static async Task VerifyUploadedFileAsync(
        OSS.Client client,
        string bucket,
        string key,
        string localPath)
    {
        var response = await client.HeadObjectAsync(new OSS.Models.HeadObjectRequest
        {
            Bucket = bucket,
            Key = key
        });
        var expectedLength = new FileInfo(localPath).Length;
        if (response.StatusCode != 200 || response.ContentLength != expectedLength)
        {
            throw new InvalidDataException(
                $"Uploaded object verification failed for '{key}' (status {response.StatusCode}, size {response.ContentLength}, expected {expectedLength}).");
        }
    }

    private static async Task UploadTextAsync(
        OSS.Client client,
        string bucket,
        string key,
        string content,
        string cacheControl)
    {
        await using var stream = new MemoryStream(Encoding.UTF8.GetBytes(content));
        var request = new OSS.Models.PutObjectRequest
        {
            Bucket = bucket,
            Key = key,
            Body = stream,
            ContentType = GetContentType(key)
        };
        request.Headers["Cache-Control"] = cacheControl;
        await client.PutObjectAsync(request);
    }

    private static async Task<string?> DownloadStringIfExistsAsync(OSS.Client client, string bucket, string key)
    {
        try
        {
            var response = await client.GetObjectAsync(new OSS.Models.GetObjectRequest
            {
                Bucket = bucket,
                Key = key
            }, HttpCompletionOption.ResponseContentRead);
            await using var body = response.Body;
            using var reader = new StreamReader(body!, Encoding.UTF8);
            return await reader.ReadToEndAsync();
        }
        catch (Exception ex) when (IsNotFound(ex))
        {
            return null;
        }
    }

    private static async Task DeleteObsoleteUpdatePackagesAsync(
        OSS.Client client,
        string bucket,
        string prefix,
        HashSet<string> retainedPackageNames)
    {
        var keys = new List<string>();
        await foreach (var page in client.ListObjectsV2Paginator(new OSS.Models.ListObjectsV2Request
        {
            Bucket = bucket,
            Prefix = $"{prefix}/"
        }).IterPageAsync())
        {
            foreach (var item in page.Contents ?? [])
            {
                if (item.Key == null || !item.Key.EndsWith(".nupkg", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var fileName = Path.GetFileName(item.Key);
                if (!retainedPackageNames.Contains(fileName))
                {
                    keys.Add(item.Key);
                }
            }
        }

        await DeleteInBatchesAsync(client, bucket, keys);
    }

    private static async Task DeleteObsoleteDownloadsAsync(
        OSS.Client client,
        string bucket,
        string prefix,
        string currentVersion,
        int keepVersions)
    {
        foreach (var rid in new[] { "win-x64", "win-arm64" })
        {
            var downloadPrefix = ReleaseLayout.CombinePrefix(prefix, $"downloads/{rid}");
            var versions = new HashSet<SemanticVersion>();
            await foreach (var page in client.ListObjectsV2Paginator(new OSS.Models.ListObjectsV2Request
            {
                Bucket = bucket,
                Prefix = $"{downloadPrefix}/"
            }).IterPageAsync())
            {
                foreach (var item in page.Contents ?? [])
                {
                    if (item.Key == null)
                    {
                        continue;
                    }

                    var relative = item.Key[(downloadPrefix.Length + 1)..];
                    var versionPart = relative.Split('/', 2)[0];
                    if (string.IsNullOrWhiteSpace(versionPart))
                    {
                        continue;
                    }

                    try
                    {
                        versions.Add(SemanticVersion.Parse(versionPart));
                    }
                    catch (Exception ex) when (ex is FormatException or ArgumentException)
                    {
                        // Ignore objects that do not use a semantic-version directory.
                    }
                }
            }

            var obsolete = ReleaseRetentionPlanner.GetObsoleteDownloadVersions(
                versions.Select(version => version.ToString()).ToArray(), currentVersion, keepVersions);
            foreach (var version in obsolete)
            {
                await DeletePrefixAsync(client, bucket, $"{downloadPrefix}/{version}/");
            }
        }
    }

    private static async Task DeletePrefixAsync(OSS.Client client, string bucket, string prefix)
    {
        var keys = new List<string>();
        await foreach (var page in client.ListObjectsV2Paginator(new OSS.Models.ListObjectsV2Request
        {
            Bucket = bucket,
            Prefix = prefix
        }).IterPageAsync())
        {
            keys.AddRange((page.Contents ?? []).Where(item => item.Key != null).Select(item => item.Key!));
        }

        await DeleteInBatchesAsync(client, bucket, keys);
    }

    private static async Task DeleteInBatchesAsync(OSS.Client client, string bucket, IReadOnlyList<string> keys)
    {
        foreach (var batch in keys.Chunk(1000))
        {
            await client.DeleteMultipleObjectsAsync(new OSS.Models.DeleteMultipleObjectsRequest
            {
                Bucket = bucket,
                Objects = batch.Select(key => new OSS.Models.DeleteObject { Key = key }).ToList()
            });
        }
    }

    private static bool IsNotFound(Exception exception)
    {
        for (Exception? current = exception; current != null; current = current.InnerException)
        {
            if (current is OSS.ServiceException serviceException &&
                string.Equals(serviceException.ErrorCode, "NoSuchKey", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (current is HttpRequestException httpException &&
                httpException.StatusCode == HttpStatusCode.NotFound)
            {
                return true;
            }
        }

        return false;
    }

    private static string GetContentType(string path)
    {
        var extension = Path.GetExtension(path).ToLowerInvariant();
        return extension switch
        {
            ".json" => "application/json; charset=utf-8",
            ".nupkg" or ".zip" => "application/octet-stream",
            ".exe" or ".msi" => "application/octet-stream",
            ".sha256" => "text/plain; charset=utf-8",
            _ => "application/octet-stream"
        };
    }

    private static string NormalizeEndpoint(string endpoint)
    {
        var trimmed = endpoint.Trim().TrimEnd('/');
        if (trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            return trimmed;
        }

        return $"https://{trimmed}";
    }

    private static string NormalizeHost(string endpoint)
    {
        var normalized = NormalizeEndpoint(endpoint);
        return new Uri(normalized).Host;
    }

    internal static string ResolvePublicBaseUrl(Options options)
    {
        return options.PublicBaseUrl ?? $"https://{options.Bucket}.{NormalizeHost(options.Endpoint)}";
    }

    internal static string InferRegion(string endpoint)
    {
        var host = NormalizeHost(endpoint);
        string region;
        if (host.StartsWith("oss-", StringComparison.OrdinalIgnoreCase))
        {
            region = host["oss-".Length..].Split('.')[0];
        }
        else
        {
            var marker = ".oss-";
            var index = host.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
            if (index < 0)
            {
                throw new ArgumentException("--region is required when it cannot be inferred from the endpoint.");
            }

            region = host[(index + marker.Length)..].Split('.')[0];
        }

        return region.EndsWith("-internal", StringComparison.OrdinalIgnoreCase)
            ? region[..^"-internal".Length]
            : region.EndsWith("-dualstack", StringComparison.OrdinalIgnoreCase)
                ? region[..^"-dualstack".Length]
                : region;
    }
}
