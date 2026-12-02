using System.Text.Json.Serialization;
using AlibabaCloud.OSS.V2;
using OSS = AlibabaCloud.OSS.V2;

namespace MsrPlayer.ReleaseTool;

public sealed record OssObjectInfo(
    [property: JsonPropertyName("key")] string Key,
    [property: JsonPropertyName("size")] long Size,
    [property: JsonPropertyName("lastModified")] DateTimeOffset? LastModified);

public sealed class OssVerificationResult
{
    [JsonPropertyName("expectedCount")]
    public int ExpectedCount { get; set; }

    [JsonPropertyName("matchedCount")]
    public int MatchedCount { get; set; }

    [JsonPropertyName("missing")]
    public List<string> Missing { get; set; } = [];

    [JsonPropertyName("sizeMismatch")]
    public List<OssSizeMismatch> SizeMismatch { get; set; } = [];

    [JsonPropertyName("feedMismatch")]
    public List<string> FeedMismatch { get; set; } = [];

    [JsonPropertyName("success")]
    public bool Success => Missing.Count == 0 && SizeMismatch.Count == 0 && FeedMismatch.Count == 0;
}

public sealed record OssSizeMismatch(
    [property: JsonPropertyName("key")] string Key,
    [property: JsonPropertyName("expected")] long Expected,
    [property: JsonPropertyName("actual")] long Actual);

[JsonSerializable(typeof(ReleasePublishResult))]
[JsonSerializable(typeof(IReadOnlyList<OssObjectInfo>))]
[JsonSerializable(typeof(OssVerificationResult))]
internal partial class ReleaseToolJsonContext : JsonSerializerContext
{
}
