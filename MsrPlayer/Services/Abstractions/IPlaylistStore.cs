using System.Collections.Generic;
using MsrPlayer.Models;

namespace MsrPlayer.Services;

/// <summary>
/// Persists the playback queue (playlist items may come from any source).
/// </summary>
public interface IPlaylistStore
{
    List<PlaylistItem> Load();

    void Save(List<PlaylistItem> playlist);
}
