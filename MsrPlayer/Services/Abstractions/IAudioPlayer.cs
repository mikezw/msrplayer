using System;
using System.Threading.Tasks;

namespace MsrPlayer.Services;

/// <summary>
/// Playback engine. The NAudio implementation is Windows-only; other platforms
/// (or test doubles) can plug in a different implementation.
/// </summary>
public interface IAudioPlayer : IDisposable
{
    PlaybackState State { get; }

    TimeSpan CurrentTime { get; }

    TimeSpan TotalTime { get; }

    float Volume { get; set; }

    Task PlayAsync(string url);

    void Pause();

    void Resume();

    void Stop();

    void Seek(TimeSpan position);

    event EventHandler? PlaybackEnded;

    event EventHandler<PlaybackState>? StateChanged;

    event EventHandler? PositionChanged;
}
