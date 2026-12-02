using System.Text.Json.Nodes;
using MsrPlayer.ReleaseTool;

namespace MsrPlayer.Tests;

public class ReleaseManifestTests
{
    [Fact]
    public void Create_ContainsDownloadAndUpdateLinks()
    {
        var artifacts = new[]
        {
            new ReleaseArtifact("win", "win-x64", "setup.exe", "Setup",
                "msrplayer/downloads/win-x64/1.2.3/MsrPlayer-win-x64-1.2.3-Setup.exe"),
            new ReleaseArtifact("win", "win-x64", "update.nupkg", "UpdatePackage",
                "msrplayer/updates/MsrPlayer-1.2.3-full.nupkg")
        };

        var manifest = ReleaseManifest.Create("1.2.3", "https://example.com", "msrplayer", artifacts);
        var root = JsonNode.Parse(manifest)!.AsObject();

        Assert.Equal("1.2.3", root["version"]!.GetValue<string>());
        Assert.Equal("https://example.com/msrplayer/downloads/win-x64/1.2.3/MsrPlayer-win-x64-1.2.3-Setup.exe",
            root["downloads"]!["win-x64"]!["Setup"]!.GetValue<string>());
        Assert.Equal("https://example.com/msrplayer/updates/releases.win.json",
            root["updates"]!["win"]!.GetValue<string>());
        Assert.Null(root["downloads"]!["win-arm64"]);
    }

    [Fact]
    public void GetPublicUrl_PreservesBasePathAndEscapesSpaces()
    {
        var url = ReleaseLayout.GetPublicUrl("https://example.com/downloads/", "msrplayer/file name.zip");

        Assert.Equal("https://example.com/downloads/msrplayer/file%20name.zip", url);
    }

    [Fact]
    public void GetPublicUrl_BaseUrlAlreadyContainsPrefix_DoesNotDuplicatePrefix()
    {
        var url = ReleaseLayout.GetPublicUrl(
            "https://example.com/msrplayer",
            "msrplayer/downloads/win-x64/1.2.3/setup.exe",
            "msrplayer");

        Assert.Equal("https://example.com/msrplayer/downloads/win-x64/1.2.3/setup.exe", url);
    }

    [Theory]
    [InlineData("oss-cn-hangzhou.aliyuncs.com", "cn-hangzhou")]
    [InlineData("https://oss-cn-beijing.aliyuncs.com", "cn-beijing")]
    [InlineData("msrplayer-downloads.oss-cn-shenzhen.aliyuncs.com", "cn-shenzhen")]
    [InlineData("oss-cn-hangzhou-internal.aliyuncs.com", "cn-hangzhou")]
    public void InferRegion_ReadsCommonEndpointForms(string endpoint, string expected)
    {
        Assert.Equal(expected, OssPublisher.InferRegion(endpoint));
    }

    [Fact]
    public void ResolvePublicBaseUrl_UsesBucketHostWhenNotConfigured()
    {
        var options = new Options
        {
            Endpoint = "oss-cn-hangzhou.aliyuncs.com",
            Bucket = "msrplayer-downloads"
        };

        Assert.Equal("https://msrplayer-downloads.oss-cn-hangzhou.aliyuncs.com",
            OssPublisher.ResolvePublicBaseUrl(options));
    }
}
