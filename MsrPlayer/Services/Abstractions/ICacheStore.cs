using System.Collections.Generic;
using System.Threading.Tasks;
using MsrPlayer.Models;

namespace MsrPlayer.Services;

/// <summary>
/// Shared cache for all sources. Files are namespaced by source id so that
/// different sources can reuse the same cid without collisions.
/// </summary>
public interface ICacheStore
{
    string CacheDirectory { get; set; }

    bool HasAudioCache(string sourceId, string cid, string sourceUrl);

    string GetAudioCachePath(string sourceId, string cid, string sourceUrl);

    Task DownloadAndCacheAudio(string sourceId, string cid, string sourceUrl);

    void DeleteAudioCache(string sourceId, string cid, string sourceUrl);

    bool HasSongDetailCache(string sourceId, string cid);

    SongDetail? GetSongDetailCache(string sourceId, string cid);

    void SaveSongDetailCache(string sourceId, string cid, SongDetail detail);

    bool HasLyricCache(string sourceId, string cid);

    string? GetLyricCache(string sourceId, string cid);

    void SaveLyricCache(string sourceId, string cid, string lrcContent);

    void SaveSongListCache(string sourceId, List<Song> songs);

    List<Song>? GetSongListCache(string sourceId);

    void ClearAllCache();
}
