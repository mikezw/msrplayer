using System.Text.Json;
using System.Text.Json.Nodes;
using Velopack;

namespace MsrPlayer.ReleaseTool;

public static class ReleaseManifest
{
    public static string Create(
        string version,
        string publicBaseUrl,
        string prefix,
        IReadOnlyList<ReleaseArtifact> artifacts)
    {
        var root = new JsonObject
        {
            ["version"] = ReleaseLayout.ToSemanticVersion(version)
        };

        foreach (var rid in new[] { "win-x64", "win-arm64" })
        {
            var downloads = new JsonObject();
            foreach (var artifact in artifacts.Where(a => a.Rid == rid &&
                         a.Category is "Setup" or "SetupChecksum" or "Msi" or "MsiChecksum" or "Portable"))
            {
                downloads[artifact.Category] = ReleaseLayout.GetPublicUrl(publicBaseUrl, artifact.ObjectKey, prefix);
            }

            if (downloads.Count > 0)
            {
                root["downloads"] ??= new JsonObject();
                root["downloads"]![rid] = downloads;
            }
        }

        var updates = new JsonObject
        {
            ["win"] = ReleaseLayout.GetPublicUrl(publicBaseUrl,
                ReleaseLayout.CombinePrefix(prefix, $"updates/{ReleaseLayout.GetFeedName("win")}"), prefix),
            ["win-arm64"] = ReleaseLayout.GetPublicUrl(publicBaseUrl,
                ReleaseLayout.CombinePrefix(prefix, $"updates/{ReleaseLayout.GetFeedName("win-arm64")}"), prefix)
        };
        root["updates"] = updates;

        return root.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
    }

    public static IReadOnlyList<string> GetRetainedPackageNames(string feedJson)
    {
        var root = JsonNode.Parse(feedJson) as JsonObject
                   ?? throw new InvalidDataException("Invalid release feed.");
        var assets = root["Assets"] as JsonArray
                     ?? throw new InvalidDataException("Invalid release feed.");
        return assets.OfType<JsonObject>()
            .Where(asset => string.Equals(asset["Type"]?.GetValue<string>(), "Full", StringComparison.OrdinalIgnoreCase))
            .Select(asset => asset["FileName"]?.GetValue<string>())
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Select(name => name!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }
}
