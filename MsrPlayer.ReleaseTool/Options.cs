namespace MsrPlayer.ReleaseTool;

public sealed class Options
{
    public string Endpoint { get; set; } = string.Empty;
    public string Bucket { get; set; } = string.Empty;
    public string? Region { get; set; }
    public string? PublicBaseUrl { get; set; }
    public string ArtifactDirectory { get; set; } = "Releases";
    public string Version { get; set; } = string.Empty;
    public string Prefix { get; set; } = "msrplayer";
    public int KeepVersions { get; set; } = 2;
    public bool ListOnly { get; set; }
    public bool VerifyOnly { get; set; }
    public bool UpdatesOnly { get; set; }
    public bool ReleaseNotesOnly { get; set; }
}
