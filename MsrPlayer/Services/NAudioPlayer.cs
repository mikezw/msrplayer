using System;
using System.Threading.Tasks;
using NAudio.Wave;

namespace MsrPlayer.Services;

/// <summary>
/// NAudio playback implementation (Windows). Keeps the playback state machine
/// thin so the ViewModel logic stays testable through <see cref="IAudioPlayer"/>.
/// </summary>
public class NAudioPlayer : IAudioPlayer
{
    private IWavePlayer? _wavePlayer;
    private MediaFoundationReader? _reader;
    private bool _disposed;
    private bool _isStoppingManually;
    private System.Timers.Timer? _positionTimer;

    /// <summary>Desired volume, kept independent of the current player
    /// instance so switching tracks does not reset it (WaveOutEvent defaults to 1f).</summary>
    private float _volume = 1f;

    /// <summary>Incremented on every Play/Stop/Dispose so a stale in-flight
    /// PlayAsync open can detect it lost the race and discard its resources.</summary>
    private int _playGeneration;

    public event EventHandler? PlaybackEnded;
    public event EventHandler<PlaybackState>? StateChanged;
    public event EventHandler? PositionChanged;

    public PlaybackState State { get; private set; } = PlaybackState.Stopped;

    public TimeSpan CurrentTime
    {
        get { return _reader?.CurrentTime ?? TimeSpan.Zero; }
    }

    public TimeSpan TotalTime
    {
        get { return _reader?.TotalTime ?? TimeSpan.Zero; }
    }

    public float Volume
    {
        get { return _volume; }
        set
        {
            _volume = Math.Clamp(value, 0f, 1f);
            if (_wavePlayer != null)
            {
                _wavePlayer.Volume = _volume;
            }
        }
    }

    public NAudioPlayer()
    {
        // 200ms keeps lyric highlighting and the progress bar responsive
        // without flooding the UI thread.
        _positionTimer = new System.Timers.Timer(200);
        _positionTimer.Elapsed += (_, _) => PositionChanged?.Invoke(this, EventArgs.Empty);
    }

    public async Task PlayAsync(string url)
    {
        var generation = ++_playGeneration;

        _isStoppingManually = true;
        _positionTimer?.Stop();
        StopInternal();
        _isStoppingManually = false;

        try
        {
            // MediaFoundationReader opens network URLs with blocking I/O and
            // WaveOutEvent.Init opens the audio device, so both run on the
            // thread pool: PlayAsync is usually awaited from UI commands and
            // must not freeze the UI while the stream is being opened.
            var (reader, player) = await Task.Run(() =>
            {
                var r = new MediaFoundationReader(url);
                try
                {
                    var p = new WaveOutEvent();
                    p.Init(r);
                    return (r, p);
                }
                catch
                {
                    r.Dispose();
                    throw;
                }
            });

            // Another Play/Stop/Dispose won the race while we were opening;
            // discard this reader/player instead of stacking a second output.
            if (generation != _playGeneration)
            {
                player.Dispose();
                reader.Dispose();
                return;
            }

            _reader = reader;
            _wavePlayer = player;
            _wavePlayer.Volume = _volume;
            _wavePlayer.PlaybackStopped += OnPlaybackStopped;

            _wavePlayer.Play();
            State = PlaybackState.Playing;
            StateChanged?.Invoke(this, State);
            _positionTimer?.Start();
            PositionChanged?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"播放失败: {ex.Message}");
            State = PlaybackState.Stopped;
            StateChanged?.Invoke(this, State);
        }
    }

    private void OnPlaybackStopped(object? sender, StoppedEventArgs e)
    {
        if (!_isStoppingManually)
        {
            _positionTimer?.Stop();
            State = PlaybackState.Stopped;
            StateChanged?.Invoke(this, State);
            PlaybackEnded?.Invoke(this, EventArgs.Empty);
        }
    }

    public void Pause()
    {
        try
        {
            if (_wavePlayer != null && _wavePlayer.PlaybackState == global::NAudio.Wave.PlaybackState.Playing)
            {
                _wavePlayer.Pause();
                State = PlaybackState.Paused;
                StateChanged?.Invoke(this, State);
                _positionTimer?.Stop();
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"暂停失败: {ex.Message}");
        }
    }

    public void Resume()
    {
        try
        {
            if (_wavePlayer != null && _wavePlayer.PlaybackState == global::NAudio.Wave.PlaybackState.Paused)
            {
                _wavePlayer.Play();
                State = PlaybackState.Playing;
                StateChanged?.Invoke(this, State);
                _positionTimer?.Start();
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"恢复播放失败: {ex.Message}");
        }
    }

    public void Stop()
    {
        _playGeneration++; // Discard any in-flight PlayAsync open
        _isStoppingManually = true;
        _positionTimer?.Stop();
        StopInternal();
        _isStoppingManually = false;
        State = PlaybackState.Stopped;
        StateChanged?.Invoke(this, State);
    }

    private void StopInternal()
    {
        try
        {
            if (_wavePlayer != null)
            {
                _wavePlayer.PlaybackStopped -= OnPlaybackStopped;
                _wavePlayer.Stop();
                _wavePlayer.Dispose();
            }

            if (_reader != null)
            {
                _reader.Dispose();
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"停止失败: {ex.Message}");
        }
        finally
        {
            _wavePlayer = null;
            _reader = null;
        }
    }

    public void Seek(TimeSpan position)
    {
        if (_reader != null)
        {
            _reader.CurrentTime = position;
            PositionChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public void Dispose()
    {
        if (!_disposed)
        {
            _playGeneration++; // Discard any in-flight PlayAsync open
            _isStoppingManually = true;
            _positionTimer?.Stop();
            _positionTimer?.Dispose();
            StopInternal();
            _disposed = true;
        }
    }
}

public enum PlaybackState
{
    Stopped,
    Playing,
    Paused
}
