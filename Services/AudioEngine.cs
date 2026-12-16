using NAudio.Wave;
using RockolaNeon.Models;

namespace RockolaNeon.Services;

sealed class AudioEngine : IDisposable
{
    readonly object _gate = new();
    WaveOutEvent? _output;
    AudioFileReader? _reader;
    DemoToneProvider? _demo;
    TimeSpan _length;
    bool _ended;
    bool _disposed;

    public event Action? Finished;

    public bool IsPlaying
    {
        get { lock (_gate) return _output?.PlaybackState == PlaybackState.Playing; }
    }

    public bool IsPaused
    {
        get { lock (_gate) return _output?.PlaybackState == PlaybackState.Paused; }
    }

    public TimeSpan Length
    {
        get { lock (_gate) return _length; }
    }

    public TimeSpan Position
    {
        get
        {
            lock (_gate)
            {
                if (_ended)
                    return _length;
                if (_reader != null)
                    return _reader.CurrentTime;
                if (_demo != null)
                    return _demo.Position;
                return TimeSpan.Zero;
            }
        }
    }

    public string? Play(Track track)
    {
        WaveOutEvent? output = null;
        try
        {
            lock (_gate)
            {
                if (_disposed)
                    return "El reproductor ya se cerró.";
                Cleanup();
                _ended = false;

                output = new WaveOutEvent { DesiredLatency = 100 };
                if (!string.IsNullOrEmpty(track.FilePath) && File.Exists(track.FilePath))
                {
                    _reader = new AudioFileReader(track.FilePath) { Volume = 0.9f };
                    _length = _reader.TotalTime > TimeSpan.Zero ? _reader.TotalTime : track.Duration;
                    output.Init(_reader);
                }
                else
                {
                    _demo = new DemoToneProvider(track.DemoSeed == 0 ? track.Title.GetHashCode() : track.DemoSeed, track.Duration);
                    _length = track.Duration;
                    output.Init(new SampleToWaveProvider(_demo));
                }

                output.PlaybackStopped += OnPlaybackStopped;
                _output = output;
            }

            output.Play();
            return null;
        }
        catch (Exception ex)
        {
            lock (_gate)
                Cleanup();
            return ex.Message;
        }
    }

    public void TogglePause()
    {
        lock (_gate)
        {
            if (_output == null)
                return;
            if (_output.PlaybackState == PlaybackState.Playing)
                _output.Pause();
            else if (_output.PlaybackState == PlaybackState.Paused)
                _output.Play();
        }
    }

    public void Stop()
    {
        lock (_gate)
            Cleanup();
    }

    void OnPlaybackStopped(object? sender, StoppedEventArgs e)
    {
        Action? finished = null;
        lock (_gate)
        {
            if (!ReferenceEquals(sender, _output))
                return;
            _ended = true;
            finished = Finished;
        }

        if (e.Exception == null)
            finished?.Invoke();
    }

    void Cleanup()
    {
        var output = _output;
        _output = null;
        _ended = false;
        if (output != null)
        {
            output.PlaybackStopped -= OnPlaybackStopped;
            try
            {
                output.Stop();
            }
            catch
            {
                // Device may already be gone.
            }
            output.Dispose();
        }

        _reader?.Dispose();
        _reader = null;
        _demo = null;
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed)
                return;
            _disposed = true;
            Cleanup();
        }
    }
}
