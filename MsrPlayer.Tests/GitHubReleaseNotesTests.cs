using MsrPlayer.ReleaseTool;

namespace MsrPlayer.Tests;

public class GitHubReleaseNotesTests
{
    [Fact]
    public void Create_UsesGitHubLinksForExistingInstallers()
    {
        var root = Path.Combine(Path.GetTempPath(), "msrplayer-release-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            File.WriteAllText(Path.Combine(root, "MsrPlayer-win-x64-1.2.3-Setup.exe"), "setup");
            File.WriteAllText(Path.Combine(root, "MsrPlayer-win-arm64-1.2.3.msi"), "msi");
            File.WriteAllText(Path.Combine(root, "MsrPlayer-win-x64-1.2.3-Portable.zip"), "portable");

            var notes = GitHubReleaseNotes.Create("mikezw/msrplayer", "v1.2.3", "1.2.3", root);

            Assert.Contains("https://github.com/mikezw/msrplayer/releases/download/v1.2.3/MsrPlayer-win-x64-1.2.3-Setup.exe", notes);
            Assert.Contains("https://github.com/mikezw/msrplayer/releases/download/v1.2.3/MsrPlayer-win-arm64-1.2.3.msi", notes);
            Assert.Contains("https://github.com/mikezw/msrplayer/releases/download/v1.2.3/MsrPlayer-win-x64-1.2.3-Portable.zip", notes);
            Assert.DoesNotContain("aliyuncs.com", notes);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }
}
