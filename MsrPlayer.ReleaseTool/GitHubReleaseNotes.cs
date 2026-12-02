using System.Text;

namespace MsrPlayer.ReleaseTool;

public static class GitHubReleaseNotes
{
    public static string Create(
        string repository,
        string tag,
        string version,
        string artifactDirectory)
    {
        var baseUrl = $"https://github.com/{repository.TrimEnd('/')}/releases/download/{tag}";
        var builder = new StringBuilder();
        builder.AppendLine("## 下载");
        builder.AppendLine();

        foreach (var rid in new[] { "win-x64", "win-arm64" })
        {
            builder.AppendLine($"### {rid}");
            builder.AppendLine();
            AppendIfExists(builder, "Setup.exe", artifactDirectory,
                $"MsrPlayer-{rid}-{version}-Setup.exe", baseUrl);
            AppendIfExists(builder, "MSI", artifactDirectory,
                $"MsrPlayer-{rid}-{version}.msi", baseUrl);
            AppendIfExists(builder, "便携版", artifactDirectory,
                $"MsrPlayer-{rid}-{version}-Portable.zip", baseUrl);
            AppendIfExists(builder, "Setup.exe SHA256", artifactDirectory,
                $"MsrPlayer-{rid}-{version}-Setup.exe.sha256", baseUrl);
            AppendIfExists(builder, "MSI SHA256", artifactDirectory,
                $"MsrPlayer-{rid}-{version}.msi.sha256", baseUrl);
            builder.AppendLine();
        }

        return builder.ToString();
    }

    private static void AppendIfExists(
        StringBuilder builder,
        string label,
        string artifactDirectory,
        string fileName,
        string baseUrl)
    {
        if (!File.Exists(Path.Combine(artifactDirectory, fileName)))
        {
            return;
        }

        var encodedName = Uri.EscapeDataString(fileName);
        builder.AppendLine($"- [{label}]({baseUrl}/{encodedName})");
    }
}
