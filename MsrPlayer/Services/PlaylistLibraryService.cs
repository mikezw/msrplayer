using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Text.Json;
using MsrPlayer.Models;

namespace MsrPlayer.Services;

/// <summary>
/// Stores playlists in playlists.json (atomic write via temp file).
/// The playback queue keeps living in playlist.json, so upgrading users keep
/// both their queue and their songs: on first run the legacy queue content is
/// copied into a "Favorites" playlist exactly once.
/// </summary>
public class PlaylistLibraryService : IPlaylistLibraryStore
{
    private const int CurrentVersion = 1;

    private readonly IPlaylistStore _queueStore;
    private readonly ILocalizationService _localizationService;
    private readonly string _libraryPath;
    private readonly JsonSerializerOptions _jsonOptions = new JsonSerializerOptions { WriteIndented = true };

    public PlaylistLibraryService(IPlaylistStore queueStore, ILocalizationService localizationService)
        : this(
            queueStore,
            localizationService,
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MsrPlayer", "playlists.json"))
    {
    }

    public PlaylistLibraryService(IPlaylistStore queueStore, ILocalizationService localizationService, string libraryPath)
    {
        _queueStore = queueStore;
        _localizationService = localizationService;
        _libraryPath = libraryPath;
    }

    public List<MusicPlaylist> Load()
    {
        try
        {
            if (File.Exists(_libraryPath))
            {
                var json = File.ReadAllText(_libraryPath);
                var file = JsonSerializer.Deserialize<PlaylistLibraryFile>(json);
                return file?.Playlists ?? new List<MusicPlaylist>();
            }

            return MigrateLegacyQueue();
        }
        catch
        {
            return new List<MusicPlaylist>();
        }
    }

    /// <summary>
    /// First run after upgrading from the single-queue version: the old
    /// playlist.json content becomes a "Favorites" playlist so nothing the
    /// user collected is lost. The queue file itself is left untouched, and
    /// the library file written here marks the migration as done.
    /// </summary>
    private List<MusicPlaylist> MigrateLegacyQueue()
    {
        var legacyItems = _queueStore.Load();
        var playlists = new List<MusicPlaylist>();

        if (legacyItems.Count > 0)
        {
            playlists.Add(new MusicPlaylist
            {
                Name = _localizationService["Library_Favorites"],
                Items = new ObservableCollection<PlaylistItem>(legacyItems)
            });
        }

        Save(playlists);
        return playlists;
    }

    public void Save(List<MusicPlaylist> playlists)
    {
        try
        {
            var directory = Path.GetDirectoryName(_libraryPath);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var json = JsonSerializer.Serialize(
                new PlaylistLibraryFile { Version = CurrentVersion, Playlists = playlists },
                _jsonOptions);

            var tempPath = _libraryPath + ".tmp";
            File.WriteAllText(tempPath, json);
            File.Move(tempPath, _libraryPath, overwrite: true);
        }
        catch
        {
            // Keep the previous file; retried on the next change.
        }
    }

    private sealed class PlaylistLibraryFile
    {
        public int Version { get; set; }

        public List<MusicPlaylist> Playlists { get; set; } = new List<MusicPlaylist>();
    }
}
