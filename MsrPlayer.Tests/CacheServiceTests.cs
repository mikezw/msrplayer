using MsrPlayer.Models;
using MsrPlayer.Services;
using Xunit;

namespace MsrPlayer.Tests;

public class CacheServiceTests : IDisposable
{
    private readonly string _cacheDirectory =
        Path.Combine(Path.GetTempPath(), "msrplayer-tests-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_cacheDirectory))
            {
                Directory.Delete(_cacheDirectory, true);
            }
        }
        catch
        {
            // Best effort cleanup of the temp directory.
        }
    }

    [Fact]
    public void SongListCache_IsIsolatedPerSource()
    {
        var cache = new CacheService(_cacheDirectory);

        cache.SaveSongListCache("source-a", new List<Song> { new() { Cid = "1", Name = "From A" } });
        cache.SaveSongListCache("source-b", new List<Song> { new() { Cid = "1", Name = "From B" } });

        Assert.Equal("From A", cache.GetSongListCache("source-a")![0].Name);
        Assert.Equal("From B", cache.GetSongListCache("source-b")![0].Name);
    }

    [Fact]
    public void AudioCachePath_IncludesSourceId()
    {
        var cache = new CacheService(_cacheDirectory);

        var a = cache.GetAudioCachePath("source-a", "same-cid", "https://example.com/song.wav");
        var b = cache.GetAudioCachePath("source-b", "same-cid", "https://example.com/song.wav");

        Assert.NotEqual(a, b);
        Assert.Contains("source-a_same-cid", a);
        Assert.Contains("source-b_same-cid", b);
    }

    [Fact]
    public void SongDetailCache_IsIsolatedPerSource()
    {
        var cache = new CacheService(_cacheDirectory);

        cache.SaveSongDetailCache("source-a", "same-cid", new SongDetail { Cid = "same-cid", SourceUrl = "a.wav" });
        cache.SaveSongDetailCache("source-b", "same-cid", new SongDetail { Cid = "same-cid", SourceUrl = "b.wav" });

        Assert.Equal("a.wav", cache.GetSongDetailCache("source-a", "same-cid")!.SourceUrl);
        Assert.Equal("b.wav", cache.GetSongDetailCache("source-b", "same-cid")!.SourceUrl);
    }

    [Fact]
    public void LegacyCacheFiles_AreMigratedToDefaultSourcePrefixOnFirstUse()
    {
        var songsDirectory = Path.Combine(_cacheDirectory, "songs");
        Directory.CreateDirectory(songsDirectory);
        File.WriteAllText(Path.Combine(songsDirectory, "legacy-cid.json"), "{}");
        File.WriteAllText(Path.Combine(_cacheDirectory, "songlist.json"), "[]");

        _ = new CacheService(_cacheDirectory);

        Assert.True(File.Exists(Path.Combine(songsDirectory, "monster-siren_legacy-cid.json")));
        Assert.False(File.Exists(Path.Combine(songsDirectory, "legacy-cid.json")));
        Assert.True(File.Exists(Path.Combine(_cacheDirectory, "songlist_monster-siren.json")));
        Assert.True(File.Exists(Path.Combine(_cacheDirectory, "cache.version")));
    }

    [Fact]
    public void Migration_DoesNotRenameFilesAlreadyPrefixedWithDefaultSourceId()
    {
        var songsDirectory = Path.Combine(_cacheDirectory, "songs");
        Directory.CreateDirectory(songsDirectory);
        File.WriteAllText(Path.Combine(songsDirectory, "monster-siren_1.json"), "{}");

        _ = new CacheService(_cacheDirectory);

        Assert.True(File.Exists(Path.Combine(songsDirectory, "monster-siren_1.json")));
        Assert.False(File.Exists(Path.Combine(songsDirectory, "monster-siren_monster-siren_1.json")));
    }

    [Fact]
    public void ChangingCacheDirectory_MigratesLegacyFilesInTheNewDirectory()
    {
        var otherDirectory = Path.Combine(Path.GetTempPath(), "msrplayer-tests-" + Guid.NewGuid().ToString("N"));

        try
        {
            Directory.CreateDirectory(Path.Combine(otherDirectory, "songs"));
            File.WriteAllText(Path.Combine(otherDirectory, "songs", "abc.json"), "{}");

            var cache = new CacheService(_cacheDirectory);
            cache.CacheDirectory = otherDirectory;

            Assert.True(File.Exists(Path.Combine(otherDirectory, "songs", "monster-siren_abc.json")));
            Assert.False(File.Exists(Path.Combine(otherDirectory, "songs", "abc.json")));
        }
        finally
        {
            try
            {
                if (Directory.Exists(otherDirectory))
                {
                    Directory.Delete(otherDirectory, true);
                }
            }
            catch
            {
                // Best effort cleanup of the temp directory.
            }
        }
    }

    [Fact]
    public void Migration_StillRunsWhenVersionMarkerAlreadyExists()
    {
        var songsDirectory = Path.Combine(_cacheDirectory, "songs");
        Directory.CreateDirectory(songsDirectory);
        File.WriteAllText(Path.Combine(_cacheDirectory, "cache.version"), "1");
        File.WriteAllText(Path.Combine(songsDirectory, "old.json"), "{}");

        _ = new CacheService(_cacheDirectory);

        Assert.True(File.Exists(Path.Combine(songsDirectory, "monster-siren_old.json")));
    }
}
