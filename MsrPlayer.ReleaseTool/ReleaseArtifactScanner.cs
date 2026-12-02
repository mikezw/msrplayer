namespace MsrPlayer.ReleaseTool;

public sealed record ReleaseArtifact(
    string Channel,
    string Rid,
    string RelativePath,
    string Category,
    string ObjectKey);

public static class ReleaseArtifactScanner
{
    public static IReadOnlyList<ReleaseArtifact> Scan(
        string artifactDirectory,
        string version,
        string prefix,
        bool updatesOnly = false)
    {
        if (!Directory.Exists(artifactDirectory))
        {
            throw new DirectoryNotFoundException($"Artifact directory not found: {artifactDirectory}");
        }

        var normalizedVersion = ReleaseLayout.ToSemanticVersion(version);
        var artifacts = new List<ReleaseArtifact>();
        foreach (var (channel, rid) in new[] { ("win", "win-x64"), ("win-arm64", "win-arm64") })
        {
            var feedPath = Path.Combine(artifactDirectory, ReleaseLayout.GetFeedName(channel));
            if (!File.Exists(feedPath))
            {
                throw new FileNotFoundException($"Missing update feed: {feedPath}");
            }

            artifacts.Add(new ReleaseArtifact(channel, rid, feedPath, "Feed",
                ReleaseLayout.CombinePrefix(prefix, $"updates/{ReleaseLayout.GetFeedName(channel)}")));

            var packageName = ReleaseLayout.GetFullPackageName(normalizedVersion, channel);
            var packagePath = Path.Combine(artifactDirectory, packageName);
            if (!File.Exists(packagePath))
            {
                throw new FileNotFoundException($"Missing full update package: {packagePath}");
            }

            artifacts.Add(new ReleaseArtifact(channel, rid, packagePath, "UpdatePackage",
                ReleaseLayout.CombinePrefix(prefix, $"updates/{packageName}")));

            if (updatesOnly)
            {
                continue;
            }

            AddIfExists(artifacts, artifactDirectory, channel, rid, prefix, normalizedVersion,
                $"MsrPlayer-{rid}-{normalizedVersion}-Setup.exe", "Setup");
            AddIfExists(artifacts, artifactDirectory, channel, rid, prefix, normalizedVersion,
                $"MsrPlayer-{rid}-{normalizedVersion}-Setup.exe.sha256", "SetupChecksum");
            AddIfExists(artifacts, artifactDirectory, channel, rid, prefix, normalizedVersion,
                $"MsrPlayer-{rid}-{normalizedVersion}.msi", "Msi");
            AddIfExists(artifacts, artifactDirectory, channel, rid, prefix, normalizedVersion,
                $"MsrPlayer-{rid}-{normalizedVersion}.msi.sha256", "MsiChecksum");
            AddIfExists(artifacts, artifactDirectory, channel, rid, prefix, normalizedVersion,
                $"MsrPlayer-{rid}-{normalizedVersion}-Portable.zip", "Portable");
            AddIfExists(artifacts, artifactDirectory, channel, rid, prefix, normalizedVersion,
                $"MsrPlayer-{rid}-Portable.zip", "Portable");
            if (channel == "win")
            {
                AddIfExists(artifacts, artifactDirectory, channel, rid, prefix, normalizedVersion,
                    "MsrPlayer-win-Portable.zip", "Portable");
            }
        }

        if (!updatesOnly && !artifacts.Any(artifact => artifact.Category is "Setup" or "Msi" or "Portable"))
        {
            throw new InvalidDataException("No installer or portable artifacts were found.");
        }

        return artifacts;
    }

    private static void AddIfExists(
        ICollection<ReleaseArtifact> artifacts,
        string artifactDirectory,
        string channel,
        string rid,
        string prefix,
        string version,
        string fileName,
        string category)
    {
        var path = Path.Combine(artifactDirectory, fileName);
        if (!File.Exists(path))
        {
            return;
        }

        var objectName = string.Equals(fileName, $"MsrPlayer-{rid}-Portable.zip", StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(fileName, "MsrPlayer-win-Portable.zip", StringComparison.OrdinalIgnoreCase)
            ? $"MsrPlayer-{rid}-{version}-Portable.zip"
            : fileName;
        var key = ReleaseLayout.CombinePrefix(prefix, $"downloads/{rid}/{version}/{objectName}");
        artifacts.Add(new ReleaseArtifact(channel, rid, path, category, key));
    }
}
