using LibVLCSharp.Shared;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;
using RockolaNeon.Models;

namespace RockolaNeon.Services;

sealed class AudioEngine : IDisposable
{
    readonly object _gate = new();
    readonly LibVLC _libVlc;
    readonly MediaPlayer _mediaPlayer;
    Media? _media;
    WaveOutEvent? _output;
    AudioFileReader? _reader;
    DemoToneProvider? _demo;
    TimeSpan _length;
    bool _ended;
    bool _mediaPaused;
    bool _isPromotionalVideo;
    bool _disposed;
    Equalizer? _activeEqualizer;

    public AudioEngine()
    {
        Core.Initialize();
        _libVlc = new LibVLC("--no-video-title-show", "--quiet");
        _mediaPlayer = new MediaPlayer(_libVlc);
        _mediaPlayer.Playing += OnMediaPlaying;
        _mediaPlayer.EndReached += OnMediaEnded;
        _ = Task.Run(SoundIntelligenceService.Preload);
    }

    public MediaPlayer MediaPlayer => _mediaPlayer;
    public event Action? Started;
    public event Action? Finished;
    public event Action? PromotionalVideoFinished;

    public bool IsPromotionalVideo
    {
        get { lock (_gate) return _isPromotionalVideo; }
    }

    public bool IsPlaying
    {
        get
        {
            lock (_gate)
                return _media != null ? _mediaPlayer.IsPlaying : _output?.PlaybackState == PlaybackState.Playing;
        }
    }

    public bool IsPaused
    {
        get
        {
            lock (_gate)
                return _media != null ? _mediaPaused : _output?.PlaybackState == PlaybackState.Paused;
        }
    }

    public TimeSpan Length
    {
        get
        {
            lock (_gate)
            {
                if (_media != null && _mediaPlayer.Length > 0)
                    return TimeSpan.FromMilliseconds(_mediaPlayer.Length);
                return _length;
            }
        }
    }

    public TimeSpan Position
    {
        get
        {
            lock (_gate)
            {
                if (_ended)
                    return Length;
                if (_media != null)
                    return TimeSpan.FromMilliseconds(Math.Max(0, _mediaPlayer.Time));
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
                _mediaPaused = false;

                if (!string.IsNullOrEmpty(track.FilePath) && File.Exists(track.FilePath))
                {
                    _media = new Media(_libVlc, track.FilePath, FromType.FromPath);
                    // Cada reproducción nueva debe comenzar desde el primer instante del archivo.
                    // No se aplica ningún seek posterior al inicio: evita saltos o interferencias audibles.
                    _media.AddOption(":start-time=0");
                    ApplySoundProfile(SoundIntelligenceService.GetCachedProfile(track.FilePath));
                    _length = track.Duration;
                    _mediaPlayer.Media = _media;
                    if (!_mediaPlayer.Play())
                    {
                        Cleanup();
                        return "LibVLC no pudo iniciar el archivo.";
                    }
                    return null;
                }

                output = new WaveOutEvent { DesiredLatency = 100 };
                _demo = new DemoToneProvider(track.DemoSeed == 0 ? track.Title.GetHashCode() : track.DemoSeed, track.Duration);
                _length = track.Duration;
                output.Init(new SampleToWaveProvider(_demo));
                output.PlaybackStopped += OnPlaybackStopped;
                _output = output;
            }

            output.Play();
            if (output.PlaybackState == PlaybackState.Playing)
                Started?.Invoke();
            return null;
        }
        catch (Exception ex)
        {
            lock (_gate)
                Cleanup();
            return ex.Message;
        }
    }

    public string? PlayPromotionalVideo(string filePath)
    {
        try
        {
            lock (_gate)
            {
                if (_disposed)
                    return "El reproductor ya se cerró.";
                if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
                    return "El video promocional no existe.";

                Cleanup();
                _ended = false;
                _mediaPaused = false;
                _isPromotionalVideo = true;
                _media = new Media(_libVlc, filePath, FromType.FromPath);
                _mediaPlayer.Media = _media;
                if (!_mediaPlayer.Play())
                {
                    Cleanup();
                    return "LibVLC no pudo iniciar el video promocional.";
                }
                return null;
            }
        }
        catch (Exception ex)
        {
            lock (_gate) Cleanup();
            return ex.Message;
        }
    }

    public void StopPromotionalVideo()
    {
        lock (_gate)
        {
            if (_isPromotionalVideo)
                Cleanup();
        }
    }

    public void TogglePause()
    {
        lock (_gate)
        {
            if (_media != null)
            {
                if (_mediaPlayer.IsPlaying)
                {
                    _mediaPlayer.Pause();
                    _mediaPaused = true;
                }
                else if (_mediaPaused)
                {
                    _mediaPlayer.Play();
                    _mediaPaused = false;
                }
                return;
            }

            if (_output?.PlaybackState == PlaybackState.Playing)
                _output.Pause();
            else if (_output?.PlaybackState == PlaybackState.Paused)
                _output.Play();
        }
    }

    public void Stop()
    {
        lock (_gate)
            Cleanup();
    }

    void OnMediaPlaying(object? sender, EventArgs e)
    {
        Action? started;
        lock (_gate)
        {
            if (_disposed || _media == null)
                return;
            started = _isPromotionalVideo ? null : Started;
        }
        started?.Invoke();
    }

    void OnMediaEnded(object? sender, EventArgs e)
    {
        Action? finished;
        lock (_gate)
        {
            if (_disposed || _media == null)
                return;
            _ended = true;
            _mediaPaused = false;
            finished = _isPromotionalVideo ? PromotionalVideoFinished : Finished;
        }
        finished?.Invoke();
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


    void ApplySoundProfile(SoundIntelligenceProfile? profile)
    {
        _mediaPlayer.Volume = 90;
        if (profile == null) return;

        if (profile.NormalizeEnabled && double.IsFinite(profile.GainDb))
        {
            var multiplier = Math.Pow(10.0, Math.Clamp(profile.GainDb, -12.0, 6.0) / 20.0);
            _mediaPlayer.Volume = Math.Clamp((int)Math.Round(90.0 * multiplier), 0, 200);
        }

        if (!profile.EqualizerEnabled || profile.EqualizerBands.Length != 10) return;
        Equalizer? equalizer = null;
        try
        {
            equalizer = new Equalizer();
            var maxBoost = 0f;
            for (uint band = 0; band < equalizer.BandCount; band++)
            {
                var amp = InterpolateEqualizer(profile.EqualizerBands, equalizer.BandFrequency(band));
                equalizer.SetAmp(amp, band);
                maxBoost = Math.Max(maxBoost, amp);
            }
            equalizer.SetPreamp(-maxBoost);
            if (_mediaPlayer.SetEqualizer(equalizer))
            {
                _activeEqualizer = equalizer;
                equalizer = null;
            }
        }
        catch { /* Si el EQ falla, la pista continúa con su audio normalizado. */ }
        finally { equalizer?.Dispose(); }
    }

    static float InterpolateEqualizer(float[] bands, float frequency)
    {
        ReadOnlySpan<float> centers = [60f, 170f, 310f, 600f, 1000f, 3000f, 6000f, 12000f, 14000f, 16000f];
        if (frequency <= centers[0]) return Math.Clamp(bands[0], -3f, 3f);
        if (frequency >= centers[^1]) return Math.Clamp(bands[^1], -3f, 3f);
        for (var i = 0; i < centers.Length - 1; i++)
        {
            if (frequency > centers[i + 1]) continue;
            var position = (Math.Log(frequency) - Math.Log(centers[i])) /
                           (Math.Log(centers[i + 1]) - Math.Log(centers[i]));
            return Math.Clamp((float)(bands[i] + (bands[i + 1] - bands[i]) * position), -3f, 3f);
        }
        return 0f;
    }

    void Cleanup()
    {
        try { _mediaPlayer.UnsetEqualizer(); } catch { /* LibVLC puede estar cerrándose. */ }
        _activeEqualizer?.Dispose();
        _activeEqualizer = null;
        var output = _output;
        _output = null;
        if (output != null)
        {
            output.PlaybackStopped -= OnPlaybackStopped;
            try { output.Stop(); }
            catch { /* El dispositivo puede haberse desconectado. */ }
            output.Dispose();
        }

        if (_media != null)
        {
            try
            {
                _mediaPlayer.Stop();
                _mediaPlayer.Media = null;
            }
            catch { /* LibVLC puede estar cerrándose. */ }
            _media.Dispose();
            _media = null;
        }

        _reader?.Dispose();
        _reader = null;
        _demo = null;
        _length = TimeSpan.Zero;
        _ended = false;
        _mediaPaused = false;
        _isPromotionalVideo = false;
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed)
                return;
            _disposed = true;
            Cleanup();
            _mediaPlayer.Playing -= OnMediaPlaying;
            _mediaPlayer.EndReached -= OnMediaEnded;
            _mediaPlayer.Dispose();
            _libVlc.Dispose();
        }
    }
}