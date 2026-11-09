using System.Collections.Generic;
using MsrPlayer.Models;

namespace MsrPlayer.Services;

/// <summary>
/// Persists the user's playlists (separate from the playback queue).
/// </summary>
public interface IPlaylistLibraryStore
{
    List<MusicPlaylist> Load();

    void Save(List<MusicPlaylist> playlists);
}
