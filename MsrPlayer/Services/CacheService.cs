using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using MsrPlayer.Models;

namespace MsrPlayer.Services;

public class CacheService : ICacheStore
{
    private const string CacheVersionFileName = "cache.version";
    private const string CacheVersion = "1";

    private readonly HttpClient _httpClient = new HttpClient();
    private readonly JsonSerializerOptions _jsonOptions = new JsonSerializerOptions { WriteIndented = true };

    private string _cacheDirectory;

    public string CacheDirectory
    {
        get { return _cacheDirectory; }
        set
        {
            _cacheDirectory = value;
            EnsureCacheDirectories();
            MigrateLegacyCacheIfNeeded();
        }
    }

    private string AudioCachePath
    {
        get { return Path.Combine(CacheDirectory, "audio"); }
    }

    private string SongCachePath
    {
        get { return Path.Combine(CacheDirectory, "songs"); }
    }

    private string LyricCachePath
    {
        get { return Path.Combine(CacheDirectory, "lyrics"); }
    }

    public CacheService()
        : this(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MsrPlayer", "cache"))
    {
    }

    public CacheService(string cacheDirectory)
    {
        // 缓存放在 %APPDATA% 下，避免自动更新替换安装目录时清空缓存
        _cacheDirectory = cacheDirectory;
        EnsureCacheDirectories();
        MigrateLegacyCacheIfNeeded();
    }

    /// <summary>
    /// Cache file names are namespaced by source: "{sourceId}_{cid}.{ext}".
    /// Different sources may reuse the same cid.
    /// </summary>
    private static string Key(string sourceId, string cid)
    {
        return $"{sourceId}_{cid}";
    }

    private string GetSongListCachePath(string sourceId)
    {
        return Path.Combine(CacheDirectory, $"songlist_{sourceId}.json");
    }

    private void EnsureCacheDirectories()
    {
        if (!Directory.Exists(AudioCachePath))
        {
            Directory.CreateDirectory(AudioCachePath);
        }

        if (!Directory.Exists(SongCachePath))
        {
            Directory.CreateDirectory(SongCachePath);
        }

        if (!Directory.Exists(LyricCachePath))
        {
            Directory.CreateDirectory(LyricCachePath);
        }
    }

    /// <summary>
    /// One-time migration from the pre-multi-source cache layout:
    /// "{cid}.{ext}" becomes "monster-siren_{cid}.{ext}", and the single
    /// "songlist.json" becomes "songlist_monster-siren.json".
    /// The rename is idempotent, so it runs on every directory change instead of
    /// trusting the version marker: the cache directory is configurable, and a
    /// directory can be added or restored after the marker was written.
    /// </summary>
    private void MigrateLegacyCacheIfNeeded()
    {
        try
        {
            RenameLegacyFiles(AudioCachePath);
            RenameLegacyFiles(SongCachePath);
            RenameLegacyFiles(LyricCachePath);

            var legacySongList = Path.Combine(CacheDirectory, "songlist.json");
            var migratedSongList = GetSongListCachePath(MonsterSirenSource.SourceId);
            if (File.Exists(legacySongList) && !File.Exists(migratedSongList))
            {
                File.Move(legacySongList, migratedSongList);
            }

            var versionPath = Path.Combine(CacheDirectory, CacheVersionFileName);
            if (!File.Exists(versionPath))
            {
                File.WriteAllText(versionPath, CacheVersion);
            }
        }
        catch
        {
            // Retry on the next launch; the operation is idempotent.
        }
    }

    private static void RenameLegacyFiles(string directory)
    {
        if (!Directory.Exists(directory))
        {
            return;
        }

        var prefix = MonsterSirenSource.SourceId + "_";
        foreach (var file in Directory.GetFiles(directory))
        {
            var fileName = Path.GetFileName(file);
            if (fileName.StartsWith(prefix, StringComparison.Ordinal))
            {
                continue;
            }

            var target = Path.Combine(directory, prefix + fileName);
            if (!File.Exists(target))
            {
                File.Move(file, target);
            }
        }
    }

    private string GetFileExtensionFromUrl(string url)
    {
        if (string.IsNullOrEmpty(url))
        {
            return "mp3";
        }

        var uri = new Uri(url);
        var fileName = Path.GetFileName(uri.LocalPath);

        if (string.IsNullOrEmpty(fileName))
        {
            return "mp3";
        }

        var extension = Path.GetExtension(fileName);
        if (string.IsNullOrEmpty(extension))
        {
            return "mp3";
        }

        return extension.TrimStart('.');
    }

    public bool HasAudioCache(string sourceId, string cid, string sourceUrl)
    {
        if (string.IsNullOrEmpty(sourceId) || string.IsNullOrEmpty(cid) || string.IsNullOrEmpty(sourceUrl))
        {
            return false;
        }

        var extension = GetFileExtensionFromUrl(sourceUrl);
        var cachePath = Path.Combine(AudioCachePath, $"{Key(sourceId, cid)}.{extension}");
        return File.Exists(cachePath);
    }

    public string GetAudioCachePath(string sourceId, string cid, string sourceUrl)
    {
        var extension = GetFileExtensionFromUrl(sourceUrl);
        return Path.Combine(AudioCachePath, $"{Key(sourceId, cid)}.{extension}");
    }

    public async Task DownloadAndCacheAudio(string sourceId, string cid, string sourceUrl)
    {
        if (string.IsNullOrEmpty(sourceId) || string.IsNullOrEmpty(cid) || string.IsNullOrEmpty(sourceUrl))
        {
            return;
        }

        var extension = GetFileExtensionFromUrl(sourceUrl);
        var cachePath = Path.Combine(AudioCachePath, $"{Key(sourceId, cid)}.{extension}");
        var tempPath = cachePath + ".tmp";

        try
        {
            // Stream into a temp file and swap it in atomically, so an
            // interrupted download never leaves a truncated file that
            // HasAudioCache would accept as a valid cache.
            using var response = await _httpClient.GetAsync(sourceUrl, HttpCompletionOption.ResponseHeadersRead);
            response.EnsureSuccessStatusCode();

            await using (var source = await response.Content.ReadAsStreamAsync())
            await using (var target = File.Create(tempPath))
            {
                await source.CopyToAsync(target);
            }

            File.Move(tempPath, cachePath, overwrite: true);
        }
        catch
        {
            TryDelete(tempPath);
            throw;
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
            // Best effort: a leftover .tmp file is ignored by the cache lookups.
        }
    }

    public bool HasSongDetailCache(string sourceId, string cid)
    {
        if (string.IsNullOrEmpty(sourceId) || string.IsNullOrEmpty(cid))
        {
            return false;
        }

        var cachePath = Path.Combine(SongCachePath, $"{Key(sourceId, cid)}.json");
        return File.Exists(cachePath);
    }

    public SongDetail? GetSongDetailCache(string sourceId, string cid)
    {
        if (string.IsNullOrEmpty(sourceId) || string.IsNullOrEmpty(cid))
        {
            return null;
        }

        var cachePath = Path.Combine(SongCachePath, $"{Key(sourceId, cid)}.json");

        if (!File.Exists(cachePath))
        {
            return null;
        }

        try
        {
            var json = File.ReadAllText(cachePath);
            return JsonSerializer.Deserialize<SongDetail>(json);
        }
        catch
        {
            return null;
        }
    }

    public void SaveSongDetailCache(string sourceId, string cid, SongDetail detail)
    {
        if (string.IsNullOrEmpty(sourceId) || string.IsNullOrEmpty(cid) || detail == null)
        {
            return;
        }

        var cachePath = Path.Combine(SongCachePath, $"{Key(sourceId, cid)}.json");
        var json = JsonSerializer.Serialize(detail, _jsonOptions);
        File.WriteAllText(cachePath, json);
    }

    public bool HasLyricCache(string sourceId, string cid)
    {
        if (string.IsNullOrEmpty(sourceId) || string.IsNullOrEmpty(cid))
        {
            return false;
        }

        var cachePath = Path.Combine(LyricCachePath, $"{Key(sourceId, cid)}.lrc");
        return File.Exists(cachePath);
    }

    public string? GetLyricCache(string sourceId, string cid)
    {
        if (string.IsNullOrEmpty(sourceId) || string.IsNullOrEmpty(cid))
        {
            return null;
        }

        var cachePath = Path.Combine(LyricCachePath, $"{Key(sourceId, cid)}.lrc");

        if (!File.Exists(cachePath))
        {
            return null;
        }

        try
        {
            return File.ReadAllText(cachePath);
        }
        catch
        {
            return null;
        }
    }

    public void SaveLyricCache(string sourceId, string cid, string lrcContent)
    {
        if (string.IsNullOrEmpty(sourceId) || string.IsNullOrEmpty(cid) || string.IsNullOrEmpty(lrcContent))
        {
            return;
        }

        var cachePath = Path.Combine(LyricCachePath, $"{Key(sourceId, cid)}.lrc");
        File.WriteAllText(cachePath, lrcContent);
    }

    public void DeleteAudioCache(string sourceId, string cid, string sourceUrl)
    {
        if (string.IsNullOrEmpty(sourceId) || string.IsNullOrEmpty(cid) || string.IsNullOrEmpty(sourceUrl))
        {
            return;
        }

        var extension = GetFileExtensionFromUrl(sourceUrl);
        var cachePath = Path.Combine(AudioCachePath, $"{Key(sourceId, cid)}.{extension}");

        if (File.Exists(cachePath))
        {
            File.Delete(cachePath);
        }
    }

    public void ClearAllCache()
    {
        if (Directory.Exists(AudioCachePath))
        {
            foreach (var file in Directory.GetFiles(AudioCachePath))
            {
                File.Delete(file);
            }
        }

        if (Directory.Exists(SongCachePath))
        {
            foreach (var file in Directory.GetFiles(SongCachePath))
            {
                File.Delete(file);
            }
        }

        if (Directory.Exists(LyricCachePath))
        {
            foreach (var file in Directory.GetFiles(LyricCachePath))
            {
                File.Delete(file);
            }
        }
    }

    public void SaveSongListCache(string sourceId, List<Song> songs)
    {
        if (string.IsNullOrEmpty(sourceId) || songs == null)
        {
            return;
        }

        try
        {
            var json = JsonSerializer.Serialize(songs, _jsonOptions);
            File.WriteAllText(GetSongListCachePath(sourceId), json);
        }
        catch
        {
        }
    }

    public List<Song>? GetSongListCache(string sourceId)
    {
        if (string.IsNullOrEmpty(sourceId))
        {
            return null;
        }

        var cachePath = GetSongListCachePath(sourceId);
        if (!File.Exists(cachePath))
        {
            return null;
        }

        try
        {
            var json = File.ReadAllText(cachePath);
            return JsonSerializer.Deserialize<List<Song>>(json);
        }
        catch
        {
            return null;
        }
    }
}
