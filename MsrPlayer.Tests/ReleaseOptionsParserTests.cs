using MsrPlayer.ReleaseTool;

namespace MsrPlayer.Tests;

public class ReleaseOptionsParserTests
{
    [Fact]
    public void Parse_ReadsConnectionParametersAndCredentialsStaySeparate()
    {
        var options = OptionsParser.Parse(
        [
            "--endpoint", "oss-cn-hangzhou.aliyuncs.com",
            "--bucket", "msrplayer-downloads",
            "--version", "1.2.3",
            "--region", "cn-hangzhou",
            "--public-base-url", "https://downloads.example.com",
            "--keep", "2"
        ]);

        Assert.Equal("oss-cn-hangzhou.aliyuncs.com", options.Endpoint);
        Assert.Equal("msrplayer-downloads", options.Bucket);
        Assert.Equal("1.2.3", options.Version);
        Assert.Equal("cn-hangzhou", options.Region);
        Assert.Equal(2, options.KeepVersions);
    }

    [Fact]
    public void Parse_DoesNotConsumeNextOptionAsValue()
    {
        var options = OptionsParser.Parse(
        [
            "--endpoint", "oss-cn-hangzhou.aliyuncs.com",
            "--bucket", "msrplayer-downloads",
            "--version", "1.2.3",
            "--region", "--keep", "2"
        ]);

        Assert.Null(options.Region);
        Assert.Equal(2, options.KeepVersions);
    }

    [Fact]
    public void Validate_InvalidInteger_ReturnsError()
    {
        var parser = new CommandLineParser(["--keep", "many"]);

        var errors = parser.Validate(new Options { KeepVersions = 2 });

        Assert.Contains(errors, error => error.Contains("--keep"));
    }

    [Fact]
    public void Parse_ListAndVerifyFlags_AreRecognized()
    {
        var listOptions = OptionsParser.Parse(
        [
            "--endpoint", "oss-cn-beijing.aliyuncs.com",
            "--bucket", "example-bucket",
            "--list"
        ]);
        var verifyOptions = OptionsParser.Parse(
        [
            "--endpoint", "oss-cn-beijing.aliyuncs.com",
            "--bucket", "example-bucket",
            "--version", "0.1.0",
            "--verify"
        ]);

        Assert.True(listOptions.ListOnly);
        Assert.False(listOptions.VerifyOnly);
        Assert.True(verifyOptions.VerifyOnly);
        Assert.Empty(new CommandLineParser([]).Validate(listOptions));
    }

    [Fact]
    public void Validate_ListAndVerifyTogether_ReturnsError()
    {
        var options = new Options { ListOnly = true, VerifyOnly = true };

        var errors = new CommandLineParser(["--list", "--verify"]).Validate(options);

        Assert.Contains(errors, error => error.Contains("cannot be used together"));
    }

    [Fact]
    public void Parse_UpdatesOnlyAndReleaseNotesOnly_AreRecognized()
    {
        var updatesOnly = OptionsParser.Parse(
        [
            "--endpoint", "oss-cn-beijing.aliyuncs.com",
            "--bucket", "example-bucket",
            "--version", "0.1.0",
            "--updates-only"
        ]);
        var notesOnly = OptionsParser.Parse(
        [
            "--artifact-dir", "Releases",
            "--version", "0.1.0",
            "--release-notes-only"
        ]);

        Assert.True(updatesOnly.UpdatesOnly);
        Assert.True(notesOnly.ReleaseNotesOnly);
        Assert.Empty(new CommandLineParser([]).Validate(notesOnly));
    }

    [Fact]
    public void Validate_UpdatesOnlyWithVerify_IsAllowed()
    {
        var options = new Options
        {
            Endpoint = "oss-cn-beijing.aliyuncs.com",
            Bucket = "example-bucket",
            Version = "0.1.0",
            UpdatesOnly = true,
            VerifyOnly = true
        };

        var errors = new CommandLineParser(["--updates-only", "--verify"]).Validate(options);

        Assert.Empty(errors);
    }

    [Fact]
    public void Validate_MissingRequiredOptions_ReturnsErrors()
    {
        var parser = new CommandLineParser([]);

        var errors = parser.Validate(new Options());

        Assert.Contains(errors, error => error.Contains("--endpoint"));
        Assert.Contains(errors, error => error.Contains("--bucket"));
        Assert.Contains(errors, error => error.Contains("--version"));
    }
}
