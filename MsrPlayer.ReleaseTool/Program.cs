using System.Text;
using System.Text.Json;
using MsrPlayer.ReleaseTool;

if (args.Length == 0 || args.Contains("--help") || args.Contains("-h"))
{
    PrintUsage();
    return 0;
}

try
{
    var options = OptionsParser.Parse(args);
    var errors = new CommandLineParser(args).Validate(options);
    if (errors.Count > 0)
    {
        foreach (var error in errors)
        {
            Console.Error.WriteLine(error);
        }

        PrintUsage();
        return 2;
    }

    if (options.ReleaseNotesOnly)
    {
        var repository = Environment.GetEnvironmentVariable("GITHUB_REPOSITORY");
        var tag = Environment.GetEnvironmentVariable("GITHUB_REF_NAME");
        if (string.IsNullOrWhiteSpace(repository) || string.IsNullOrWhiteSpace(tag))
        {
            Console.Error.WriteLine("GITHUB_REPOSITORY and GITHUB_REF_NAME must be set to generate release notes.");
            return 2;
        }

        var notes = GitHubReleaseNotes.Create(repository, tag, options.Version, options.ArtifactDirectory);
        var notesPath = Path.Combine(options.ArtifactDirectory, "github-release-notes.md");
        await File.WriteAllTextAsync(notesPath, notes, new UTF8Encoding(false));
        return 0;
    }

    var accessKeyId = Environment.GetEnvironmentVariable("OSS_ACCESS_KEY_ID");
    var accessKeySecret = Environment.GetEnvironmentVariable("OSS_ACCESS_KEY_SECRET");
    if (string.IsNullOrWhiteSpace(accessKeyId) || string.IsNullOrWhiteSpace(accessKeySecret))
    {
        Console.Error.WriteLine("OSS_ACCESS_KEY_ID and OSS_ACCESS_KEY_SECRET must be set in the environment.");
        return 2;
    }

    var publisher = new OssPublisher();
    if (options.ListOnly)
    {
        var objects = await publisher.ListAsync(options, accessKeyId, accessKeySecret);
        Console.WriteLine(JsonSerializer.Serialize(objects, ReleaseToolJsonContext.Default.IReadOnlyListOssObjectInfo));
        return 0;
    }

    if (options.VerifyOnly)
    {
        var verification = await publisher.VerifyAsync(options, accessKeyId, accessKeySecret);
        Console.WriteLine(JsonSerializer.Serialize(verification, ReleaseToolJsonContext.Default.OssVerificationResult));
        return verification.Success ? 0 : 1;
    }

    var result = await publisher.PublishAsync(options, accessKeyId, accessKeySecret);
    if (!options.UpdatesOnly)
    {
        var manifestJson = await File.ReadAllTextAsync(result.ManifestPath);
        var releaseNotesPath = Path.Combine(options.ArtifactDirectory, "github-release-notes.md");
        await File.WriteAllTextAsync(releaseNotesPath, ReleaseNotes.CreateDownloadLinks(manifestJson), new UTF8Encoding(false));
    }

    Console.WriteLine(JsonSerializer.Serialize(result, ReleaseToolJsonContext.Default.ReleasePublishResult));
    return 0;
}
catch (Exception ex)
{
    Console.Error.WriteLine($"Publish failed: {ex.Message}");
    return 1;
}

static void PrintUsage()
{
    Console.WriteLine("""
        MsrPlayer.ReleaseTool

        Uploads Velopack update assets to Alibaba Cloud OSS and keeps the latest versions.

        Required for upload and verify:
          --endpoint <endpoint>       OSS endpoint, for example oss-cn-hangzhou.aliyuncs.com
          --bucket <bucket>           Target OSS bucket
          --version <version>         Release version, for example 1.2.3

        Optional:
          --region <region>           OSS region, for example cn-hangzhou
          --public-base-url <url>     Public HTTPS base URL used in release links
          --artifact-dir <path>       Directory containing vpk output (default: Releases)
          --prefix <prefix>           OSS key prefix (default: msrplayer)
          --keep <count>              Versions to retain (default: 2)
          --updates-only             Upload only Velopack feeds and full update packages
          --release-notes-only       Generate GitHub Release download links without OSS access
          --list                     List objects under the prefix without uploading
          --verify                   Compare local artifacts with OSS object names and sizes

        --list does not require --version. --list and --verify are mutually exclusive.
        --updates-only can be combined with --verify to check only update assets.
        Credentials are read only from OSS_ACCESS_KEY_ID and OSS_ACCESS_KEY_SECRET.
        """);
}
