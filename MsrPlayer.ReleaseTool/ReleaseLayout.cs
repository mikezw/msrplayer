using System.Text.Json.Serialization;
using Velopack;

namespace MsrPlayer.ReleaseTool;

public static class ReleaseLayout
{
    public const string PackageId = "MsrPlayer";

    public static string NormalizePrefix(string prefix)
    {
        return prefix.Trim().Trim('/');
    }

    public static string CombinePrefix(string prefix, string path)
    {
        var normalizedPrefix = NormalizePrefix(prefix);
        var normalizedPath = path.Trim('/');
        return string.IsNullOrEmpty(normalizedPrefix)
            ? normalizedPath
            : $"{normalizedPrefix}/{normalizedPath}";
    }

    public static string GetUpdatePrefix(string prefix)
    {
        return CombinePrefix(prefix, "updates");
    }

    public static string GetFeedName(string channel)
    {
        return $"releases.{channel}.json";
    }

    public static string GetFullPackageName(string version, string channel)
    {
        var suffix = channel == "win" ? string.Empty : $"-{channel}";
        return $"{PackageId}-{version}{suffix}-full.nupkg";
    }

    public static string GetPublicUrl(string publicBaseUrl, string key, string? prefix = null)
    {
        var baseUri = new Uri(publicBaseUrl.TrimEnd('/') + "/", UriKind.Absolute);
        var relativeKey = key.TrimStart('/');
        if (!string.IsNullOrWhiteSpace(prefix))
        {
            var normalizedPrefix = NormalizePrefix(prefix).TrimEnd('/') + "/";
            var basePath = baseUri.AbsolutePath.TrimStart('/');
            if (basePath.EndsWith(normalizedPrefix, StringComparison.OrdinalIgnoreCase) &&
                relativeKey.StartsWith(normalizedPrefix, StringComparison.OrdinalIgnoreCase))
            {
                relativeKey = relativeKey[normalizedPrefix.Length..];
            }
        }

        relativeKey = relativeKey.Replace("%", "%25", StringComparison.Ordinal);
        return new Uri(baseUri, relativeKey).AbsoluteUri;
    }

    public static string ToSemanticVersion(string version)
    {
        return SemanticVersion.Parse(version).ToString();
    }

    public static bool TryExtractInstallerVersion(string fileName, string rid, out string version)
    {
        version = string.Empty;
        var prefix = $"{PackageId}-{rid}-";
        if (!fileName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ||
            !fileName.EndsWith("-Setup.exe", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var rawVersion = fileName[prefix.Length..^"-Setup.exe".Length];
        if (string.IsNullOrWhiteSpace(rawVersion))
        {
            return false;
        }

        try
        {
            var parsed = SemanticVersion.Parse(rawVersion);
            if (parsed.ToString() != rawVersion)
            {
                return false;
            }

            version = rawVersion;
            return true;
        }
        catch (Exception ex) when (ex is FormatException or ArgumentException)
        {
            return false;
        }
    }
}

public sealed class ReleasePublishResult
{
    [JsonPropertyName("version")]
    public string Version { get; set; } = string.Empty;

    [JsonPropertyName("manifestPath")]
    public string ManifestPath { get; set; } = string.Empty;

    [JsonPropertyName("downloads")]
    public Dictionary<string, Dictionary<string, string>> Downloads { get; set; } = new();

    [JsonPropertyName("updates")]
    public Dictionary<string, string> Updates { get; set; } = new();

    [JsonPropertyName("deletedVersions")]
    public List<string> DeletedVersions { get; set; } = [];
}

