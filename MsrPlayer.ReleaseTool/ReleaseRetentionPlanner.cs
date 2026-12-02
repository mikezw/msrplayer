using Velopack;

namespace MsrPlayer.ReleaseTool;

public static class ReleaseRetentionPlanner
{
    public static IReadOnlyList<string> GetObsoleteDownloadVersions(
        IReadOnlyList<string> remoteVersions,
        string currentVersion,
        int keepVersions)
    {
        if (keepVersions < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(keepVersions));
        }

        var versions = new HashSet<SemanticVersion>();
        foreach (var value in remoteVersions)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                continue;
            }

            try
            {
                versions.Add(SemanticVersion.Parse(value));
            }
            catch (Exception ex) when (ex is FormatException or ArgumentException)
            {
                // Ignore values that are not semantic versions.
            }
        }

        var current = SemanticVersion.Parse(currentVersion);
        if (!versions.Contains(current))
        {
            throw new InvalidOperationException(
                $"Current version {currentVersion} is missing from the remote version list.");
        }

        var retained = versions.OrderByDescending(version => version)
            .Take(keepVersions)
            .ToHashSet();
        return versions.Where(version => !retained.Contains(version))
            .OrderBy(version => version)
            .Select(version => version.ToString())
            .ToArray();
    }
}
