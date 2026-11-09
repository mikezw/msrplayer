using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MsrPlayer.Models;

namespace MsrPlayer.Services;

/// <summary>
/// A music store that provides its own song list, song details (with playback
/// URLs) and lyrics. Each source owns its response parsing; callers only see
/// the shared models.
/// </summary>
public interface IMusicSource
{
    /// <summary>Unique identifier; used as the cache and playlist namespace.</summary>
    string Id { get; }

    /// <summary>Display name shown in the source switcher.</summary>
    string DisplayName { get; }

    Task<List<Song>> GetSongsAsync(CancellationToken cancellationToken = default);

    Task<SongDetail?> GetSongDetailAsync(string cid, CancellationToken cancellationToken = default);

    Task<string> GetLyricAsync(string cid, SongDetail detail, CancellationToken cancellationToken = default);
}
