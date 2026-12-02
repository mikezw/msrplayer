using System.Text;
using System.Text.Json.Nodes;

namespace MsrPlayer.ReleaseTool;

public static class ReleaseNotes
{
    public static string CreateDownloadLinks(string manifestJson)
    {
        var root = JsonNode.Parse(manifestJson)!.AsObject();
        var builder = new StringBuilder();
        builder.AppendLine("## 下载");
        builder.AppendLine();

        foreach (var rid in new[] { "win-x64", "win-arm64" })
        {
            var downloads = root["downloads"]?[rid] as JsonObject;
            if (downloads == null)
            {
                continue;
            }

            builder.AppendLine($"### {rid}");
            builder.AppendLine();
            AppendLink(builder, "Setup.exe", downloads["Setup"]?.GetValue<string>());
            AppendLink(builder, "MSI", downloads["Msi"]?.GetValue<string>());
            AppendLink(builder, "便携版", downloads["Portable"]?.GetValue<string>());
            AppendLink(builder, "Setup.exe SHA256", downloads["SetupChecksum"]?.GetValue<string>());
            AppendLink(builder, "MSI SHA256", downloads["MsiChecksum"]?.GetValue<string>());
            builder.AppendLine();
        }

        return builder.ToString();
    }

    private static void AppendLink(StringBuilder builder, string label, string? url)
    {
        if (!string.IsNullOrWhiteSpace(url))
        {
            builder.AppendLine($"- [{label}]({url})");
        }
    }
}
