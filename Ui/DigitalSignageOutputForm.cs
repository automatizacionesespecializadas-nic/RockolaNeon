using LibVLCSharp.Shared;
using LibVLCSharp.WinForms;
using RockolaNeon.Models;
using RockolaNeon.Services;

namespace RockolaNeon.Ui;

sealed class DigitalSignageOutputForm : Form
{
    readonly PictureBox _picture = new()
    {
        Dock = DockStyle.Fill,
        BackColor = Color.Black,
        SizeMode = PictureBoxSizeMode.Zoom
    };
    readonly VideoView _videoView = new()
    {
        Dock = DockStyle.Fill,
        BackColor = Color.Black,
        Visible = false
    };
    readonly System.Windows.Forms.Timer _timer = new() { Interval = 500 };
    readonly LibVLC _libVlc;
    readonly MediaPlayer _mediaPlayer;
    Media? _media;
    DigitalSignageSettings _settings;
    string[] _content = [];
    int _index = -1;
    DateTime _nextRotation = DateTime.MinValue;
    DateTime _nextRefresh = DateTime.MinValue;
    string? _currentPath;
    Screen? _targetScreen;
    IWin32Window? _owner;
    bool _allowPromotionalVideos = true;
    bool _advancing;
    bool _disposed;

    public DigitalSignageOutputForm(DigitalSignageSettings settings)
    {
        _settings = settings;
        Core.Initialize();
        _libVlc = new LibVLC("--no-video-title-show", "--quiet");
        _mediaPlayer = new MediaPlayer(_libVlc);
        _mediaPlayer.EndReached += OnVideoEnded;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        BackColor = Color.Black;
        Controls.Add(_picture);
        Controls.Add(_videoView);
        _videoView.MediaPlayer = _mediaPlayer;
        _timer.Tick += (_, _) => TickSignage();
    }

    protected override bool ShowWithoutActivation => true;

    public void ShowOnScreen(Screen screen, IWin32Window owner, DigitalSignageSettings settings,
        bool allowPromotionalVideos)
    {
        _targetScreen = screen;
        _owner = owner;
        ApplySettings(settings);
        SetVideoAllowed(allowPromotionalVideos);
        Bounds = screen.Bounds;
        if (_content.Length == 0 && DateTime.UtcNow >= _nextRefresh)
            RefreshPlaylist(force: true);
        if (!_timer.Enabled)
            _timer.Start();
        if (HasPlayableContent() && !Visible)
            Show(owner);
        if (Visible)
            BringToFront();
    }

    public void SetVideoAllowed(bool allowed)
    {
        if (_allowPromotionalVideos == allowed)
            return;
        _allowPromotionalVideos = allowed;
        if (!allowed && _media != null)
        {
            StopVideo();
            ShowNextContent();
        }
        else if (allowed && _content.Length > 0 &&
                 (_currentPath == null ||
                  (DigitalSignageService.IsVideo(_currentPath) && _media == null)))
        {
            // La rotación iniciará el video desde el Timer, después de que la ventana
            // y el VideoView estén visibles y tengan su handle nativo creado.
            _nextRotation = DateTime.UtcNow;
        }
    }

    public void PauseOutput()
    {
        _timer.Stop();
        var wasPlayingVideo = _media != null;
        StopVideo();
        if (wasPlayingVideo)
        {
            _currentPath = null;
            _nextRotation = DateTime.UtcNow;
        }
        if (Visible)
            Hide();
    }

    public void ApplySettings(DigitalSignageSettings settings)
    {
        var folderChanged = !string.Equals(_settings.ContentFolder, settings.ContentFolder,
            StringComparison.OrdinalIgnoreCase);
        _settings = settings with { RotationSeconds = Math.Clamp(settings.RotationSeconds, 5, 60) };
        if (folderChanged)
            RefreshPlaylist(force: true);
        else if (_content.Length == 0 && _settings.Enabled)
            RefreshPlaylist(force: true);
    }

    void TickSignage()
    {
        if (!_settings.Enabled)
        {
            HideOutput();
            return;
        }

        var now = DateTime.UtcNow;
        if (now >= _nextRefresh)
            RefreshPlaylist(force: false);
        if (!HasPlayableContent())
        {
            StopVideo();
            HideOutput();
            return;
        }
        if (!Visible && _owner != null && _targetScreen != null)
        {
            Bounds = _targetScreen.Bounds;
            Show(_owner);
            BringToFront();
        }
        if (_media != null)
            return;
        if (now >= _nextRotation)
            ShowNextContent();
    }

    void RefreshPlaylist(bool force)
    {
        _nextRefresh = DateTime.UtcNow.AddSeconds(3);
        var refreshed = DigitalSignageService.GetContentFiles(_settings.ContentFolder);
        if (!force && refreshed.SequenceEqual(_content, StringComparer.OrdinalIgnoreCase))
            return;

        var previous = _currentPath;
        _content = refreshed;
        var retainedIndex = previous == null ? -1 :
            Array.FindIndex(_content, path => string.Equals(path, previous, StringComparison.OrdinalIgnoreCase));
        _index = retainedIndex;
        if (_content.Length == 0)
        {
            StopVideo();
            ClearImage();
            return;
        }
        if (retainedIndex >= 0)
        {
            if (DigitalSignageService.IsVideo(previous!) && !_allowPromotionalVideos)
            {
                StopVideo();
                ShowNextContent();
            }
            else
            {
                _nextRotation = DateTime.UtcNow.AddSeconds(_settings.RotationSeconds);
            }
            return;
        }
        StopVideo();
        ShowNextContent();
    }

    bool HasPlayableContent() =>
        _content.Any(path => !DigitalSignageService.IsVideo(path) || _allowPromotionalVideos);

    void ShowNextContent()
    {
        if (_content.Length == 0 || !HasPlayableContent())
        {
            StopVideo();
            HideOutput();
            return;
        }

        var next = _index;
        for (var attempt = 0; attempt < _content.Length; attempt++)
        {
            if (_settings.RandomOrder && _content.Length > 1)
            {
                do { next = Random.Shared.Next(_content.Length); }
                while (next == _index && _content.Length > 1);
            }
            else
            {
                next = (next + 1) % _content.Length;
            }

            var candidate = _content[next];
            if (DigitalSignageService.IsVideo(candidate) && !_allowPromotionalVideos)
                continue;

            if (DigitalSignageService.IsVideo(candidate))
            {
                if (PlayVideo(candidate))
                    return;
                continue;
            }

            try
            {
                using var stream = new FileStream(candidate, FileMode.Open, FileAccess.Read,
                    FileShare.ReadWrite | FileShare.Delete);
                using var source = Image.FromStream(stream);
                var bitmap = new Bitmap(source);
                StopVideo();
                var old = _picture.Image;
                _picture.Image = bitmap;
                old?.Dispose();
                _picture.Visible = true;
                _videoView.Visible = false;
                _index = next;
                _currentPath = candidate;
                _nextRotation = DateTime.UtcNow.AddSeconds(_settings.RotationSeconds);
                if (!Visible && _owner != null)
                    Show(_owner);
                return;
            }
            catch
            {
                // Un archivo dañado no bloquea la rotación: se intenta el siguiente.
            }
        }

        HideOutput();
        _nextRotation = DateTime.UtcNow.AddSeconds(2);
    }

    bool PlayVideo(string path)
    {
        try
        {
            StopVideo();
            ClearImage();
            _picture.Visible = false;
            _videoView.Visible = true;
            _media = new Media(_libVlc, path, FromType.FromPath);
            _mediaPlayer.Media = _media;
            if (!_mediaPlayer.Play())
            {
                StopVideo();
                return false;
            }
            _currentPath = path;
            _index = Array.FindIndex(_content, item =>
                string.Equals(item, path, StringComparison.OrdinalIgnoreCase));
            _nextRotation = DateTime.MaxValue;
            if (!Visible && _owner != null)
                Show(_owner);
            BringToFront();
            return true;
        }
        catch
        {
            StopVideo();
            return false;
        }
    }

    void OnVideoEnded(object? sender, EventArgs e)
    {
        if (_disposed || IsDisposed || !IsHandleCreated)
            return;
        try
        {
            BeginInvoke(() =>
            {
                if (_disposed || IsDisposed || _advancing)
                    return;
                _advancing = true;
                try
                {
                    StopVideo();
                    ShowNextContent();
                }
                finally
                {
                    _advancing = false;
                }
            });
        }
        catch (InvalidOperationException) { }
    }

    void StopVideo()
    {
        var media = _media;
        _media = null;
        if (media == null)
            return;
        try { _mediaPlayer.Stop(); } catch { }
        try { _mediaPlayer.Media = null; } catch { }
        media.Dispose();
        _videoView.Visible = false;
    }

    void ClearImage()
    {
        var old = _picture.Image;
        _picture.Image = null;
        old?.Dispose();
        _picture.Visible = false;
    }

    void HideOutput()
    {
        if (Visible)
            Hide();
    }

    public void StopOutput()
    {
        _timer.Stop();
        StopVideo();
        ClearImage();
        if (!IsDisposed)
            Close();
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _disposed = true;
        _timer.Stop();
        _timer.Dispose();
        StopVideo();
        ClearImage();
        _mediaPlayer.EndReached -= OnVideoEnded;
        _videoView.MediaPlayer = null;
        _mediaPlayer.Dispose();
        _libVlc.Dispose();
        base.OnFormClosed(e);
    }
}
