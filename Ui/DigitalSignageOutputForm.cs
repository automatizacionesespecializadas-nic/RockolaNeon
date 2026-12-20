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
    readonly System.Windows.Forms.Timer _timer = new() { Interval = 500 };
    readonly Action<string> _playPromotionalVideo;
    readonly Action _stopPromotionalVideo;
    DigitalSignageSettings _settings;
    string[] _content = [];
    int _index = -1;
    DateTime _nextRotation = DateTime.MinValue;
    DateTime _nextRefresh = DateTime.MinValue;
    string? _currentPath;
    Screen? _targetScreen;
    IWin32Window? _owner;
    bool _allowPromotionalVideos = true;
    bool _disposed;

    public DigitalSignageOutputForm(DigitalSignageSettings settings,
        Action<string> playPromotionalVideo, Action stopPromotionalVideo)
    {
        _settings = settings;
        _playPromotionalVideo = playPromotionalVideo;
        _stopPromotionalVideo = stopPromotionalVideo;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        BackColor = Color.Black;
        Controls.Add(_picture);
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
        if (!allowed && _currentPath != null && DigitalSignageService.IsVideo(_currentPath))
        {
            _stopPromotionalVideo();
            _currentPath = null;
            _nextRotation = DateTime.UtcNow;
            ShowNextContent();
        }
        else if (allowed && _content.Length > 0 &&
                 (_currentPath == null ||
                  (DigitalSignageService.IsVideo(_currentPath) && !_timer.Enabled)))
        {
            _nextRotation = DateTime.UtcNow;
        }
    }

    public void PauseOutput()
    {
        _timer.Stop();
        if (_currentPath != null && DigitalSignageService.IsVideo(_currentPath))
        {
            _stopPromotionalVideo();
            _currentPath = null;
        }
        if (Visible)
            Hide();
    }

    public void PromotionalVideoFinished()
    {
        if (_disposed || IsDisposed)
            return;
        _currentPath = null;
        _nextRotation = DateTime.UtcNow;
        if (_allowPromotionalVideos && _settings.Enabled)
            ShowNextContent();
    }

    public void PromotionalVideoFailed()
    {
        if (_disposed || IsDisposed)
            return;
        _currentPath = null;
        _nextRotation = DateTime.UtcNow.AddSeconds(2);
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
            ClearImage();
            HideOutput();
            return;
        }
        if (!Visible && _owner != null && _targetScreen != null)
        {
            Bounds = _targetScreen.Bounds;
            Show(_owner);
            BringToFront();
        }
        if (_currentPath != null && DigitalSignageService.IsVideo(_currentPath))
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
            if (previous != null && DigitalSignageService.IsVideo(previous))
                _stopPromotionalVideo();
            _currentPath = null;
            ClearImage();
            return;
        }
        if (retainedIndex >= 0)
        {
            if (DigitalSignageService.IsVideo(previous!) && !_allowPromotionalVideos)
            {
                _stopPromotionalVideo();
                _currentPath = null;
                ShowNextContent();
            }
            else if (!DigitalSignageService.IsVideo(previous!))
            {
                _nextRotation = DateTime.UtcNow.AddSeconds(_settings.RotationSeconds);
            }
            return;
        }
        if (previous != null && DigitalSignageService.IsVideo(previous))
            _stopPromotionalVideo();
        _currentPath = null;
        ClearImage();
        ShowNextContent();
    }

    bool HasPlayableContent() =>
        _content.Any(path => !DigitalSignageService.IsVideo(path) || _allowPromotionalVideos);

    void ShowNextContent()
    {
        if (_content.Length == 0 || !HasPlayableContent())
        {
            ClearImage();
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
            if (DigitalSignageService.IsVideo(candidate))
            {
                if (!_allowPromotionalVideos)
                    continue;

                ClearImage();
                _currentPath = candidate;
                _index = next;
                _nextRotation = DateTime.MaxValue;
                if (!Visible && _owner != null)
                    Show(_owner);
                _playPromotionalVideo(candidate);
                return;
            }

            try
            {
                using var stream = new FileStream(candidate, FileMode.Open, FileAccess.Read,
                    FileShare.ReadWrite | FileShare.Delete);
                using var source = Image.FromStream(stream);
                var bitmap = new Bitmap(source);
                var old = _picture.Image;
                _picture.Image = bitmap;
                old?.Dispose();
                _picture.Visible = true;
                _currentPath = candidate;
                _index = next;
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

        _nextRotation = DateTime.UtcNow.AddSeconds(2);
        HideOutput();
    }

    void ClearImage()
    {
        var old = _picture.Image;
        _picture.Image = null;
        old?.Dispose();
    }

    void HideOutput()
    {
        if (Visible)
            Hide();
    }

    public void StopOutput()
    {
        _timer.Stop();
        if (_currentPath != null && DigitalSignageService.IsVideo(_currentPath))
            _stopPromotionalVideo();
        _currentPath = null;
        ClearImage();
        if (!IsDisposed)
            Close();
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _disposed = true;
        _timer.Stop();
        _timer.Dispose();
        if (_currentPath != null && DigitalSignageService.IsVideo(_currentPath))
            _stopPromotionalVideo();
        ClearImage();
        base.OnFormClosed(e);
    }
}
