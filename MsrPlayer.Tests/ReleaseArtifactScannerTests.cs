using MsrPlayer.ReleaseTool;

namespace MsrPlayer.Tests;

public class ReleaseArtifactScannerTests
{
    [Fact]
    public void Scan_FindsFeedsPackagesAndInstallers()
    {
        var root = Path.Combine(Path.GetTempPath(), "msrplayer-release-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            foreach (var channel in new[] { "win", "win-arm64" })
            {
                File.WriteAllText(Path.Combine(root, ReleaseLayout.GetFeedName(channel)), "{}");
                File.WriteAllText(Path.Combine(root, ReleaseLayout.GetFullPackageName("1.2.3", channel)), "package");
            }

            File.WriteAllText(Path.Combine(root, "MsrPlayer-win-x64-1.2.3-Setup.exe"), "setup");
            File.WriteAllText(Path.Combine(root, "MsrPlayer-win-arm64-1.2.3.msi"), "msi");
            File.WriteAllText(Path.Combine(root, "MsrPlayer-win-Portable.zip"), "portable");

            var artifacts = ReleaseArtifactScanner.Scan(root, "1.2.3", "msrplayer");

            Assert.Contains(artifacts, a => a.Category == "Setup" && a.ObjectKey.EndsWith("win-x64/1.2.3/MsrPlayer-win-x64-1.2.3-Setup.exe"));
            Assert.Contains(artifacts, a => a.Category == "Msi" && a.ObjectKey.EndsWith("win-arm64/1.2.3/MsrPlayer-win-arm64-1.2.3.msi"));
            Assert.Contains(artifacts, a => a.Category == "Portable" && a.ObjectKey.EndsWith("win-x64/1.2.3/MsrPlayer-win-x64-1.2.3-Portable.zip"));
            Assert.Contains(artifacts, a => a.Category == "UpdatePackage" && a.ObjectKey.EndsWith("updates/MsrPlayer-1.2.3-full.nupkg"));
            Assert.Contains(artifacts, a => a.Category == "Feed" && a.ObjectKey.EndsWith("updates/releases.win-arm64.json"));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void Scan_UpdatesOnly_ExcludesInstallers()
    {
        var root = Path.Combine(Path.GetTempPath(), "msrplayer-release-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            foreach (var channel in new[] { "win", "win-arm64" })
            {
                File.WriteAllText(Path.Combine(root, ReleaseLayout.GetFeedName(channel)), "{}");
                File.WriteAllText(Path.Combine(root, ReleaseLayout.GetFullPackageName("1.2.3", channel)), "package");
            }

            File.WriteAllText(Path.Combine(root, "MsrPlayer-win-x64-1.2.3-Setup.exe"), "setup");

            var artifacts = ReleaseArtifactScanner.Scan(root, "1.2.3", "msrplayer", updatesOnly: true);

            Assert.Equal(4, artifacts.Count);
            Assert.All(artifacts, artifact => Assert.True(artifact.Category is "Feed" or "UpdatePackage"));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void Scan_MissingPackage_Throws()
    {
        var root = Path.Combine(Path.GetTempPath(), "msrplayer-release-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            foreach (var channel in new[] { "win", "win-arm64" })
            {
                File.WriteAllText(Path.Combine(root, ReleaseLayout.GetFeedName(channel)), "{}");
            }

            Assert.Throws<FileNotFoundException>(() => ReleaseArtifactScanner.Scan(root, "1.2.3", "msrplayer"));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }
}
