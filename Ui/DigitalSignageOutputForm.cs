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
    readonly System.Windows.Forms.Timer _timer = new() { Interval = 1000 };
    DigitalSignageSettings _settings;
    string[] _images = [];
    int _index = -1;
    DateTime _nextRotation = DateTime.MinValue;
    DateTime _nextRefresh = DateTime.MinValue;
    string? _currentPath;
    Screen? _targetScreen;
    IWin32Window? _owner;

    public DigitalSignageOutputForm(DigitalSignageSettings settings)
    {
        _settings = settings;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        BackColor = Color.Black;
        Controls.Add(_picture);
        _timer.Tick += (_, _) => TickSignage();
    }

    protected override bool ShowWithoutActivation => true;

    public void ShowOnScreen(Screen screen, IWin32Window owner, DigitalSignageSettings settings)
    {
        _targetScreen = screen;
        _owner = owner;
        ApplySettings(settings);
        Bounds = screen.Bounds;
        if (_images.Length == 0 && DateTime.UtcNow >= _nextRefresh)
            RefreshPlaylist(force: true);
        if (!_timer.Enabled)
            _timer.Start();
        if (_images.Length > 0 && !Visible)
            Show(owner);
        if (Visible)
            BringToFront();
    }

    public void PauseOutput()
    {
        _timer.Stop();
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
        else if (_images.Length == 0 && _settings.Enabled)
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
        if (_images.Length == 0)
        {
            HideOutput();
            return;
        }
        if (!Visible && _owner != null && _targetScreen != null)
        {
            Bounds = _targetScreen.Bounds;
            Show(_owner);
            BringToFront();
        }
        if (now >= _nextRotation)
            ShowNextImage();
    }

    void RefreshPlaylist(bool force)
    {
        _nextRefresh = DateTime.UtcNow.AddSeconds(3);
        var refreshed = DigitalSignageService.GetImages(_settings.ContentFolder);
        if (!force && refreshed.SequenceEqual(_images, StringComparer.OrdinalIgnoreCase))
            return;

        var previous = _currentPath;
        _images = refreshed;
        var retainedIndex = previous == null ? -1 :
            Array.FindIndex(_images, path => string.Equals(path, previous, StringComparison.OrdinalIgnoreCase));
        _index = retainedIndex;
        if (_images.Length == 0)
        {
            ClearImage();
            return;
        }
        if (retainedIndex >= 0)
        {
            _nextRotation = DateTime.UtcNow.AddSeconds(_settings.RotationSeconds);
            return;
        }
        ShowNextImage();
    }

    void ShowNextImage()
    {
        if (_images.Length == 0)
            return;

        var next = _index;
        if (_settings.RandomOrder && _images.Length > 1)
        {
            while (next == _index)
                next = Random.Shared.Next(_images.Length);
        }
        else
        {
            next = (_index + 1) % _images.Length;
        }

        for (var attempt = 0; attempt < _images.Length; attempt++)
        {
            var candidate = _images[next];
            try
            {
                using var stream = new FileStream(candidate, FileMode.Open, FileAccess.Read,
                    FileShare.ReadWrite | FileShare.Delete);
                using var source = Image.FromStream(stream);
                var bitmap = new Bitmap(source);
                var old = _picture.Image;
                _picture.Image = bitmap;
                old?.Dispose();
                _index = next;
                _currentPath = candidate;
                _nextRotation = DateTime.UtcNow.AddSeconds(_settings.RotationSeconds);
                return;
            }
            catch
            {
                next = (next + 1) % _images.Length;
            }
        }

        RefreshPlaylist(force: true);
        if (_images.Length > 0)
            _nextRotation = DateTime.UtcNow.AddSeconds(2);
    }

    void ClearImage()
    {
        var old = _picture.Image;
        _picture.Image = null;
        old?.Dispose();
        _currentPath = null;
        _index = -1;
    }

    void HideOutput()
    {
        if (Visible)
            Hide();
    }

    public void StopOutput()
    {
        _timer.Stop();
        ClearImage();
        if (!IsDisposed)
            Close();
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _timer.Stop();
        _timer.Dispose();
        ClearImage();
        base.OnFormClosed(e);
    }
}