using System.Globalization;
using MsrPlayer.Models;
using MsrPlayer.Services;
using Xunit;

namespace MsrPlayer.Tests;

public class PlaylistLibraryServiceTests : IDisposable
{
    private readonly string _directory =
        Path.Combine(Path.GetTempPath(), "msrplayer-lib-" + Guid.NewGuid().ToString("N"));

    private readonly string _queuePath;
    private readonly string _libraryPath;

    public PlaylistLibraryServiceTests()
    {
        Directory.CreateDirectory(_directory);
        _queuePath = Path.Combine(_directory, "playlist.json");
        _libraryPath = Path.Combine(_directory, "playlists.json");
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_directory))
            {
                Directory.Delete(_directory, true);
            }
        }
        catch
        {
            // Best effort cleanup of the temp directory.
        }
    }

    [Fact]
    public void Load_WithLegacyQueue_MigratesIntoFavoritesPlaylist()
    {
        var queueStore = new PlaylistService(_queuePath);
        queueStore.Save(new List<PlaylistItem> { Item("a"), Item("b") });

        var service = new PlaylistLibraryService(queueStore, new FakeLocalization(), _libraryPath);
        var playlists = service.Load();

        var favorites = Assert.Single(playlists);
        Assert.Equal("Library_Favorites", favorites.Name);
        Assert.Equal(2, favorites.Items.Count);
        Assert.True(File.Exists(_libraryPath));
    }

    [Fact]
    public void Load_WithLegacyQueue_KeepsQueueFileIntact()
    {
        var queueStore = new PlaylistService(_queuePath);
        queueStore.Save(new List<PlaylistItem> { Item("a") });

        var service = new PlaylistLibraryService(queueStore, new FakeLocalization(), _libraryPath);
        service.Load();

        // The playback queue is a separate concern and must survive the migration.
        Assert.Single(queueStore.Load());
    }

    [Fact]
    public void Load_SecondTime_DoesNotDuplicateMigratedPlaylist()
    {
        var queueStore = new PlaylistService(_queuePath);
        queueStore.Save(new List<PlaylistItem> { Item("a") });

        new PlaylistLibraryService(queueStore, new FakeLocalization(), _libraryPath).Load();
        var second = new PlaylistLibraryService(queueStore, new FakeLocalization(), _libraryPath).Load();

        Assert.Single(second);
    }

    [Fact]
    public void Load_WithoutLegacyQueue_ReturnsEmptyLibrary()
    {
        var service = new PlaylistLibraryService(new PlaylistService(_queuePath), new FakeLocalization(), _libraryPath);

        Assert.Empty(service.Load());
    }

    [Fact]
    public void SaveAndLoad_RoundTripsPlaylists()
    {
        var service = new PlaylistLibraryService(new PlaylistService(_queuePath), new FakeLocalization(), _libraryPath);
        var playlist = new MusicPlaylist { Name = "Road trip" };
        playlist.Items.Add(Item("x"));

        service.Save(new List<MusicPlaylist> { playlist });
        var loaded = service.Load();

        var single = Assert.Single(loaded);
        Assert.Equal("Road trip", single.Name);
        Assert.Equal("x", single.Items[0].Cid);
    }

    private static PlaylistItem Item(string cid) => new()
    {
        SourceId = MonsterSirenSource.SourceId,
        Cid = cid,
        Name = "Song " + cid,
        Artist = "Artist"
    };

    private sealed class FakeLocalization : ILocalizationService
    {
        public CultureInfo CurrentCulture => CultureInfo.InvariantCulture;

        public string this[string key] => key;

        public event EventHandler? LanguageChanged;

        public string Format(string key, params object[] args) => key;

        public void ChangeLanguage(AppLanguage language) => LanguageChanged?.Invoke(this, EventArgs.Empty);
    }
}
