using MsrPlayer.ReleaseTool;

namespace MsrPlayer.Tests;

public class ReleaseRetentionPlannerTests
{
    [Fact]
    public void GetObsoleteDownloadVersions_KeepsNewestTwo()
    {
        var obsolete = ReleaseRetentionPlanner.GetObsoleteDownloadVersions(
            ["1.0.0", "1.1.0", "1.2.0", "1.3.0"], "1.3.0", 2);

        Assert.Equal(["1.0.0", "1.1.0"], obsolete);
    }

    [Fact]
    public void GetObsoleteDownloadVersions_UsesSemanticVersionOrdering()
    {
        var obsolete = ReleaseRetentionPlanner.GetObsoleteDownloadVersions(
            ["1.2.0", "1.10.0", "2.0.0"], "2.0.0", 2);

        Assert.Equal(["1.2.0"], obsolete);
    }

    [Fact]
    public void GetObsoleteDownloadVersions_CurrentVersionMissing_Throws()
    {
        Assert.Throws<InvalidOperationException>(() =>
            ReleaseRetentionPlanner.GetObsoleteDownloadVersions(["1.0.0"], "1.1.0", 2));
    }
}
