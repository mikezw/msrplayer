using Velopack;

namespace MsrPlayer.ReleaseTool;

public static class OptionsParser
{
    public static Options Parse(string[] args)
    {
        var parser = new CommandLineParser(args);
        return new Options
        {
            Endpoint = parser.GetString("endpoint") ?? string.Empty,
            Bucket = parser.GetString("bucket") ?? string.Empty,
            Region = parser.GetString("region"),
            PublicBaseUrl = parser.GetString("public-base-url"),
            ArtifactDirectory = parser.GetString("artifact-dir") ?? "Releases",
            Version = parser.GetString("version") ?? string.Empty,
            Prefix = parser.GetString("prefix") ?? "msrplayer",
            KeepVersions = parser.GetInt("keep") ?? 2,
            ListOnly = parser.HasFlag("list"),
            VerifyOnly = parser.HasFlag("verify"),
            UpdatesOnly = parser.HasFlag("updates-only"),
            ReleaseNotesOnly = parser.HasFlag("release-notes-only")
        };
    }
}

public sealed class CommandLineParser
{
    private readonly Dictionary<string, string?> _values = new(StringComparer.OrdinalIgnoreCase);

    public CommandLineParser(IEnumerable<string> args)
    {
        var items = args.ToArray();
        for (var index = 0; index < items.Length; index++)
        {
            var current = items[index];
            if (current == null || !current.StartsWith("--", StringComparison.Ordinal))
            {
                continue;
            }

            var withoutDashes = current[2..];
            var separatorIndex = withoutDashes.IndexOf('=');
            if (separatorIndex >= 0)
            {
                _values[withoutDashes[..separatorIndex]] = withoutDashes[(separatorIndex + 1)..];
                continue;
            }

            if (index + 1 < items.Length && items[index + 1] is { } next &&
                !next.StartsWith("--", StringComparison.Ordinal))
            {
                _values[withoutDashes] = next;
                index++;
            }
            else
            {
                _values[withoutDashes] = null;
            }
        }
    }

    public bool HasFlag(string name)
    {
        return _values.TryGetValue(name, out var value) &&
               (value == null || value.Equals("true", StringComparison.OrdinalIgnoreCase));
    }

    public string? GetString(string name)
    {
        return _values.TryGetValue(name, out var value) && !string.IsNullOrWhiteSpace(value)
            ? value.Trim()
            : null;
    }

    public int? GetInt(string name)
    {
        var value = GetString(name);
        return int.TryParse(value, out var result) ? result : null;
    }

    public List<string> Validate(Options options)
    {
        var errors = new List<string>();
        if (!options.ReleaseNotesOnly)
        {
            if (string.IsNullOrWhiteSpace(options.Endpoint))
            {
                errors.Add("--endpoint is required.");
            }

            if (string.IsNullOrWhiteSpace(options.Bucket))
            {
                errors.Add("--bucket is required.");
            }
        }

        if (options.ListOnly && options.VerifyOnly)
        {
            errors.Add("--list and --verify cannot be used together.");
        }

        if (options.ReleaseNotesOnly && (options.ListOnly || options.VerifyOnly || options.UpdatesOnly))
        {
            errors.Add("--release-notes-only cannot be combined with other modes.");
        }

        if (!options.ListOnly)
        {
            if (string.IsNullOrWhiteSpace(options.Version))
            {
                errors.Add("--version is required.");
            }
            else if (!TryParseVersion(options.Version, out _))
            {
                errors.Add("--version must be a valid version such as 1.2.3.");
            }
        }

        if (_values.TryGetValue("keep", out var keepValue) && keepValue != null &&
            !int.TryParse(keepValue, out _))
        {
            errors.Add("--keep must be an integer.");
        }

        if (options.KeepVersions < 1)
        {
            errors.Add("--keep must be at least 1.");
        }

        if (string.IsNullOrWhiteSpace(options.ArtifactDirectory))
        {
            errors.Add("--artifact-dir cannot be empty.");
        }

        return errors;
    }

    private static bool TryParseVersion(string? value, out SemanticVersion version)
    {
        version = null!;
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        try
        {
            version = SemanticVersion.Parse(value);
            return true;
        }
        catch (Exception ex) when (ex is FormatException or ArgumentException)
        {
            return false;
        }
    }
}
