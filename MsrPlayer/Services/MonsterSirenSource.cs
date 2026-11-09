using System.Collections.Generic;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using MsrPlayer.Models;

namespace MsrPlayer.Services;

/// <summary>
/// Monster Siren Records store. Response parsing lives here; callers only see
/// the shared models.
/// </summary>
public class MonsterSirenSource : IMusicSource
{
    public const string SourceId = "monster-siren";

    private const string BaseUrl = "https://monster-siren.hypergryph.com/api";

    private readonly HttpClient _httpClient = new HttpClient();
    private readonly JsonSerializerOptions _jsonOptions = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };

    public string Id => SourceId;

    public string DisplayName => "Monster Siren Records";

    public async Task<List<Song>> GetSongsAsync(CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.GetStringAsync($"{BaseUrl}/songs", cancellationToken);
        var data = JsonSerializer.Deserialize<SongListResponse>(response, _jsonOptions);
        var songs = data?.Data.List ?? new List<Song>();

        foreach (var song in songs)
        {
            song.SourceId = SourceId;
        }

        return songs;
    }

    public async Task<SongDetail?> GetSongDetailAsync(string cid, CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.GetStringAsync($"{BaseUrl}/song/{cid}", cancellationToken);
        var data = JsonSerializer.Deserialize<SongDetailResponse>(response, _jsonOptions);
        var detail = data?.Data;

        if (detail != null)
        {
            detail.SourceId = SourceId;
        }

        return detail;
    }

    public async Task<string> GetLyricAsync(string cid, SongDetail detail, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(detail.LyricUrl))
        {
            return string.Empty;
        }

        try
        {
            return await _httpClient.GetStringAsync(detail.LyricUrl, cancellationToken);
        }
        catch
        {
            return string.Empty;
        }
    }
}
