using System.Text.Json.Nodes;
using MsrPlayer.ReleaseTool;

namespace MsrPlayer.Tests;

public class ReleaseFeedUtilityTests
{
    [Fact]
    public void MergeAndRetain_KeepsNewestTwoFullReleases()
    {
        var current = CreateFeed(FullAsset("1.3.0", "MsrPlayer-1.3.0-full.nupkg"));
        var remote = CreateFeed(
            FullAsset("1.0.0", "MsrPlayer-1.0.0-full.nupkg"),
            FullAsset("1.1.0", "MsrPlayer-1.1.0-full.nupkg"),
            FullAsset("1.2.0", "MsrPlayer-1.2.0-full.nupkg"));

        var result = ReleaseFeedUtility.MergeAndRetain(current, remote, "1.3.0", 2);

        Assert.Equal(["1.3.0", "1.2.0"], GetVersions(result.FeedJson));
        Assert.Equal(["1.0.0", "1.1.0"], result.DeletedVersions);
    }

    [Fact]
    public void MergeAndRetain_FirstRelease_KeepsCurrentVersion()
    {
        var current = CreateFeed(FullAsset("1.0.0", "MsrPlayer-1.0.0-full.nupkg"));

        var result = ReleaseFeedUtility.MergeAndRetain(current, null, "1.0.0", 2);

        Assert.Equal(["1.0.0"], GetVersions(result.FeedJson));
        Assert.Empty(result.DeletedVersions);
    }

    [Fact]
    public void MergeAndRetain_SameVersion_DoesNotDuplicateAssets()
    {
        var current = CreateFeed(FullAsset("1.1.0", "MsrPlayer-1.1.0-full.nupkg"));
        var remote = CreateFeed(FullAsset("1.1.0", "MsrPlayer-1.1.0-full.nupkg"));

        var result = ReleaseFeedUtility.MergeAndRetain(current, remote, "1.1.0", 2);

        Assert.Single(GetVersions(result.FeedJson));
    }

    [Fact]
    public void MergeAndRetain_Downgrade_Throws()
    {
        var current = CreateFeed(FullAsset("1.0.0", "MsrPlayer-1.0.0-full.nupkg"));
        var remote = CreateFeed(FullAsset("1.1.0", "MsrPlayer-1.1.0-full.nupkg"));

        Assert.Throws<InvalidOperationException>(() =>
            ReleaseFeedUtility.MergeAndRetain(current, remote, "1.0.0", 2));
    }

    [Fact]
    public void MergeAndRetain_RemovesDeltaAssets()
    {
        var current = CreateFeed(
            FullAsset("1.1.0", "MsrPlayer-1.1.0-full.nupkg"),
            DeltaAsset("1.1.0", "MsrPlayer-1.1.0-delta.nupkg"));

        var result = ReleaseFeedUtility.MergeAndRetain(current, null, "1.1.0", 2);

        Assert.Single(GetVersions(result.FeedJson));
        Assert.DoesNotContain("delta", result.FeedJson, StringComparison.OrdinalIgnoreCase);
    }

    private static string CreateFeed(params JsonObject[] assets)
    {
        var root = new JsonObject
        {
            ["Assets"] = new JsonArray(assets.Select(asset => (JsonNode)JsonNode.Parse(asset.ToJsonString())!).ToArray())
        };
        return root.ToJsonString();
    }

    private static JsonObject FullAsset(string version, string fileName)
    {
        return new JsonObject
        {
            ["PackageId"] = "MsrPlayer",
            ["Version"] = version,
            ["Type"] = "Full",
            ["FileName"] = fileName,
            ["SHA1"] = new string('a', 40),
            ["Size"] = 1234
        };
    }

    private static JsonObject DeltaAsset(string version, string fileName)
    {
        var asset = FullAsset(version, fileName);
        asset["Type"] = "Delta";
        return asset;
    }

    private static string[] GetVersions(string feedJson)
    {
        var root = JsonNode.Parse(feedJson)!.AsObject();
        return root["Assets"]!.AsArray().Select(asset => asset!["Version"]!.GetValue<string>()).ToArray();
    }
}
