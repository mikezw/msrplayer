using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using MsrPlayer.Models;

namespace MsrPlayer.Services;

public class PlaylistService : IPlaylistStore
{
    private readonly string _playlistPath;

    public PlaylistService()
        : this(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MsrPlayer", "playlist.json"))
    {
    }

    public PlaylistService(string playlistPath)
    {
        _playlistPath = playlistPath;
    }

    public List<PlaylistItem> Load()
    {
        try
        {
            if (!File.Exists(_playlistPath))
            {
                return new List<PlaylistItem>();
            }

            var json = File.ReadAllText(_playlistPath);
            var items = JsonSerializer.Deserialize<List<PlaylistItem>>(json) ?? new List<PlaylistItem>();

            // Legacy entries predate multi-source support; they all belong to
            // the default source.
            foreach (var item in items)
            {
                if (string.IsNullOrEmpty(item.SourceId))
                {
                    item.SourceId = MonsterSirenSource.SourceId;
                }
            }

            return items;
        }
        catch
        {
            return new List<PlaylistItem>();
        }
    }

    public void Save(List<PlaylistItem> playlist)
    {
        try
        {
            var directory = Path.GetDirectoryName(_playlistPath);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var json = JsonSerializer.Serialize(playlist, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(_playlistPath, json);
        }
        catch
        {
        }
    }
}