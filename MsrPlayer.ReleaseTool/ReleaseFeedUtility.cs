using System.Text.Json;
using System.Text.Json.Nodes;
using Velopack;

namespace MsrPlayer.ReleaseTool;

public static class ReleaseFeedUtility
{
    public static ReleaseFeedMergeResult MergeAndRetain(
        string currentFeedJson,
        string? remoteFeedJson,
        string currentVersion,
        int keepVersions)
    {
        if (keepVersions < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(keepVersions));
        }

        var currentVersionParsed = SemanticVersion.Parse(currentVersion);
        var currentAssets = ReadAssets(currentFeedJson);
        var remoteAssets = remoteFeedJson == null ? [] : ReadAssets(remoteFeedJson);

        var currentPackageId = "MsrPlayer";
        var currentPackage = currentAssets.FirstOrDefault(asset =>
            string.Equals(GetString(asset, "PackageId"), currentPackageId, StringComparison.OrdinalIgnoreCase) &&
            IsFullAsset(asset) && Equals(GetVersion(asset), currentVersionParsed));
        if (currentPackage == null)
        {
            throw new InvalidDataException(
                $"The current feed does not contain a full package for MsrPlayer {currentVersionParsed}.");
        }

        var remoteLatest = remoteAssets
            .Where(IsFullAsset)
            .Select(GetVersion)
            .Where(v => v != null)
            .OrderByDescending(v => v!)
            .FirstOrDefault();

        if (remoteLatest != null && currentVersionParsed < remoteLatest)
        {
            throw new InvalidOperationException(
                $"Version {currentVersionParsed} is older than the latest published version {remoteLatest}.");
        }

        var merged = new Dictionary<string, JsonObject>(StringComparer.OrdinalIgnoreCase);
        foreach (var asset in remoteAssets.Concat(currentAssets))
        {
            if (!IsFullAsset(asset))
            {
                continue;
            }

            var key = string.Join("|",
                GetString(asset, "PackageId"),
                GetString(asset, "Version"),
                GetString(asset, "FileName"));
            merged[key] = Clone(asset);
        }

        var allFullAssets = merged.Values.Where(IsFullAsset).ToArray();
        var retainedVersions = allFullAssets
            .Select(GetVersion)
            .Where(v => v != null)
            .Distinct()
            .OrderByDescending(v => v!)
            .Take(keepVersions)
            .ToHashSet();

        if (!retainedVersions.Contains(currentVersionParsed))
        {
            throw new InvalidOperationException("The current release was not included in the retained feed.");
        }

        var retainedAssets = allFullAssets
            .Where(asset => GetVersion(asset) is { } version && retainedVersions.Contains(version))
            .OrderByDescending(asset => GetVersion(asset))
            .ThenBy(asset => GetString(asset, "FileName"), StringComparer.Ordinal)
            .ToArray();

        var deletedVersions = allFullAssets
            .Select(GetVersion)
            .Where(v => v != null && !retainedVersions.Contains(v))
            .Distinct()
            .OrderBy(v => v)
            .Select(v => v!.ToString())
            .ToArray();

        var feed = new JsonObject
        {
            ["Assets"] = new JsonArray(retainedAssets.Select(asset =>
                (JsonNode)JsonNode.Parse(asset.ToJsonString())!).ToArray())
        };

        return new ReleaseFeedMergeResult(
            feed.ToJsonString(new JsonSerializerOptions { WriteIndented = true }),
            deletedVersions);
    }

    private static JsonObject[] ReadAssets(string json)
    {
        var root = JsonNode.Parse(json) as JsonObject
                   ?? throw new InvalidDataException("The release feed must be a JSON object.");
        var assets = root["Assets"] as JsonArray
                     ?? throw new InvalidDataException("The release feed must contain an Assets array.");
        return assets.OfType<JsonObject>().ToArray();
    }

    private static bool IsFullAsset(JsonObject asset)
    {
        var type = GetString(asset, "Type");
        return string.Equals(type, "Full", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(type, "1", StringComparison.Ordinal);
    }

    private static SemanticVersion? GetVersion(JsonObject asset)
    {
        var value = GetString(asset, "Version");
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        try
        {
            return SemanticVersion.Parse(value);
        }
        catch (Exception ex) when (ex is FormatException or ArgumentException)
        {
            return null;
        }
    }

    private static string? GetString(JsonObject asset, string propertyName)
    {
        return asset[propertyName]?.GetValue<string>();
    }

    private static JsonObject Clone(JsonObject asset)
    {
        return JsonNode.Parse(asset.ToJsonString())!.AsObject();
    }
}

public sealed record ReleaseFeedMergeResult(string FeedJson, IReadOnlyList<string> DeletedVersions);
