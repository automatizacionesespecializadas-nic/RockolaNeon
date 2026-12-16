using RockolaNeon.Models;
using RockolaNeon.Services;
using RockolaNeon.Ui;

namespace RockolaNeon;

sealed class MainForm : Form
{
    const string Letters = "*ABCDEFGHIJKLMNOPQRSTUVWXYZ#";

    readonly LibraryLoad _library;
    readonly AudioEngine _audio = new();
    readonly AlbumMatrixControl _matrix = new();
    readonly TrackListControl _tracks = new();
    readonly NowPlayingControl _now = new();
    readonly AlphabetCarousel _carousel = new();
    readonly System.Windows.Forms.Timer _timer;
    readonly List<Album> _visible = [];
    readonly List<QueueItem> _queue = [];

    BrowseMode _mode = BrowseMode.ByArtist;
    FocusZone _zone = FocusZone.Albums;
    int _albumIndex;
    int _trackIndex;
    int _letterIndex;
    int _queuePos = -1;
    int _headerH = 88;
    float _phase;
    bool _overlay;
    DateTime _overlaySeen;
    string? _error;
    Rectangle _modeRect;
    Rectangle _exitRect;

    public MainForm()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        UpdateStyles();

        Text = "RockolaNeon";
        KeyPreview = true;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        BackColor = Palette.Bg;
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = Palette.Body;
        DoubleBuffered = true;

        _library = MusicLibrary.Load();
        _audio.Finished += OnAudioFinished;

        _carousel.Letters = Letters;
        _carousel.Visible = false;
        Controls.Add(_matrix);
        Controls.Add(_tracks);
        Controls.Add(_now);
        Controls.Add(_carousel);

        _matrix.ItemClicked += (_, index) => SelectAlbum(index, FocusZone.Albums);
        _matrix.ItemDoubleClicked += (_, index) => SelectAlbum(index, FocusZone.Tracks);
        _matrix.WheelStep += (_, delta) =>
        {
            SetZone(FocusZone.Albums);
            MoveAlbum(delta);
        };

        _tracks.ItemClicked += (_, index) =>
        {
            _trackIndex = index;
            SetZone(FocusZone.Tracks);
            BindSelection();
        };
        _tracks.ItemDoubleClicked += (_, index) =>
        {
            _trackIndex = index;
            SetZone(FocusZone.Tracks);
            PlaySelected();
        };
        _tracks.WheelStep += (_, delta) =>
        {
            SetZone(FocusZone.Tracks);
            MoveTrack(delta);
        };
        _tracks.IsQueued = IsQueued;

        _timer = new System.Windows.Forms.Timer { Interval = 33 };
        _timer.Tick += (_, _) => Animate();
        _timer.Start();
        Rebuild(jumpToStart: true);
    }

    Album? SelectedAlbum => _albumIndex >= 0 && _albumIndex < _visible.Count ? _visible[_albumIndex] : null;

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        var screen = Screen.PrimaryScreen ?? Screen.AllScreens[0];
        Bounds = screen.Bounds;
        LayoutChrome();
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        LayoutChrome();
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _timer.Stop();
        _timer.Dispose();
        _audio.Dispose();
        _library.DisposeCovers();
        base.OnFormClosed(e);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        var key = keyData & Keys.KeyCode;
        var control = (keyData & Keys.Control) == Keys.Control;
        switch (key)
        {
            case Keys.F1:
                ToggleMode();
                return true;
            case Keys.Left:
                NudgeLetter(-1);
                return true;
            case Keys.Right:
                NudgeLetter(1);
                return true;
            case Keys.Up:
                Move(-1);
                TouchOverlay();
                return true;
            case Keys.Down:
                Move(1);
                TouchOverlay();
                return true;
            case Keys.Tab:
                SetZone(_zone == FocusZone.Albums ? FocusZone.Tracks : FocusZone.Albums);
                BindSelection();
                return true;
            case Keys.Enter:
                if (_overlay)
                    HideOverlay();
                else if (_zone == FocusZone.Albums)
                    SetZone(FocusZone.Tracks);
                else
                    PlaySelected();
                BindSelection();
                return true;
            case Keys.Escape:
                if (_overlay)
                    HideOverlay();
                else if (_zone == FocusZone.Tracks)
                    SetZone(FocusZone.Albums);
                BindSelection();
                return true;
            case Keys.Space:
                _audio.TogglePause();
                PublishNow();
                return true;
            case Keys.Q when control:
                Close();
                return true;
        }

        return base.ProcessCmdKey(ref msg, keyData);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (_modeRect.Contains(e.Location))
            ToggleMode();
        else if (_exitRect.Contains(e.Location))
            Close();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        Cursor = _modeRect.Contains(e.Location) || _exitRect.Contains(e.Location) ? Cursors.Hand : Cursors.Default;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var graphics = e.Graphics;
        Palette.Prepare(graphics);
        graphics.Clear(Palette.Bg);
        using (var left = new SolidBrush(Color.FromArgb(32, Palette.Cyan)))
            graphics.FillEllipse(left, -200, -180, 560, 420);
        using (var right = new SolidBrush(Color.FromArgb(28, Palette.Magenta)))
            graphics.FillEllipse(right, Width - 380, -120, 460, 320);
        using (var bottom = new SolidBrush(Color.FromArgb(22, Palette.Green)))
            graphics.FillEllipse(bottom, Width / 3, Height - 160, 420, 220);

        using var ink = new SolidBrush(Palette.Ink);
        using var magenta = new SolidBrush(Palette.Magenta);
        using var muted = new SolidBrush(Palette.Muted);
        graphics.DrawString("ROCKOLA", Palette.Logo, ink, 28, 12);
        var word = graphics.MeasureString("ROCKOLA", Palette.Logo);
        graphics.DrawString("NEON", Palette.Logo, magenta, 24 + word.Width, 12);

        var filter = Letters[_letterIndex] == '*' ? "TODO" : Letters[_letterIndex].ToString();
        var mode = _mode == BrowseMode.ByArtist ? "POR ARTISTA" : "POR ÁLBUM";
        var zone = _zone == FocusZone.Albums ? "FOCO ÁLBUMES" : "FOCO PISTAS";
        var catalog = _library.IsDemo ? "CATÁLOGO DE MUESTRA  ·  carpeta Musica vacía" : _library.Folder;
        graphics.DrawString($"{catalog}    ·    {_library.Albums.Count} ÁLBUMES    ·    {zone}    ·    FILTRO {filter}", Palette.Small, muted, 30, _headerH - 28);

        DrawChromeButton(graphics, _modeRect, $"{mode}    F1", Palette.Cycle(_phase));
        DrawChromeButton(graphics, _exitRect, "SALIR", Palette.Magenta);
    }

    void LayoutChrome()
    {
        if (ClientSize.Width < 320 || ClientSize.Height < 240)
            return;

        _headerH = Math.Max(86, (int)(ClientSize.Height * 0.085));
        var gap = Math.Max(14, ClientSize.Width / 100);
        var top = _headerH + gap / 2;
        var panels = ClientSize.Width - gap * 3;
        var leftW = (int)Math.Round(panels * 0.60);
        var rightW = panels - leftW;
        var rightX = gap + leftW + gap;
        var nowH = Math.Clamp((int)(ClientSize.Height * 0.20), 136, 210);
        var bottom = ClientSize.Height - gap;

        _matrix.Bounds = new Rectangle(gap, top, leftW, bottom - top);
        _now.Bounds = new Rectangle(rightX, bottom - nowH, rightW, nowH);
        _tracks.Bounds = new Rectangle(rightX, top, rightW, Math.Max(80, _now.Top - top - gap));

        var carouselW = Math.Min(980, ClientSize.Width - 80);
        _carousel.Bounds = new Rectangle((ClientSize.Width - carouselW) / 2, (ClientSize.Height - 240) / 2, carouselW, 240);
        _modeRect = new Rectangle(ClientSize.Width - 390, 18, 230, 42);
        _exitRect = new Rectangle(ClientSize.Width - 140, 18, 108, 42);
        _carousel.BringToFront();
        Invalidate();
    }

    void Animate()
    {
        _phase += 0.075f;
        if (_overlay && (DateTime.UtcNow - _overlaySeen).TotalSeconds >= 2)
            HideOverlay();

        var glow = 0.5f + 0.5f * MathF.Sin(_phase);
        _matrix.Phase = _phase;
        _tracks.Phase = _phase;
        _carousel.Phase = _phase;
        _matrix.ZoneActive = _zone == FocusZone.Albums;
        _tracks.ZoneActive = _zone == FocusZone.Tracks;
        _matrix.Invalidate();
        _tracks.Invalidate();
        if (_carousel.Visible)
            _carousel.Invalidate();
        PublishNow(glow);
        Invalidate(new Rectangle(0, 0, ClientSize.Width, _headerH + 4));
    }

    void ToggleMode()
    {
        _mode = _mode == BrowseMode.ByArtist ? BrowseMode.ByAlbum : BrowseMode.ByArtist;
        Rebuild(jumpToStart: false);
    }

    void NudgeLetter(int direction)
    {
        if (!_overlay)
        {
            var album = SelectedAlbum;
            var seed = album == null
                ? '*'
                : Palette.Initial(_mode == BrowseMode.ByArtist ? album.Artist : album.Title);
            var found = Letters.IndexOf(seed);
            _letterIndex = found < 0 ? 0 : found;
            _overlay = true;
            _carousel.Visible = true;
            _carousel.BringToFront();
        }

        _letterIndex = (_letterIndex + direction + Letters.Length) % Letters.Length;
        _overlaySeen = DateTime.UtcNow;
        Rebuild(jumpToStart: true);
    }

    void TouchOverlay()
    {
        if (_overlay)
            _overlaySeen = DateTime.UtcNow;
    }

    void HideOverlay()
    {
        _overlay = false;
        _carousel.Visible = false;
    }

    void Move(int delta)
    {
        if (_zone == FocusZone.Tracks)
            MoveTrack(delta);
        else
            MoveAlbum(delta);
    }

    void MoveAlbum(int delta)
    {
        if (_visible.Count == 0)
            return;
        var next = _albumIndex < 0 ? 0 : _albumIndex + delta;
        if (next < 0)
            next = _visible.Count - 1;
        if (next >= _visible.Count)
            next = 0;
        _albumIndex = next;
        _trackIndex = 0;
        BindSelection();
    }

    void MoveTrack(int delta)
    {
        var album = SelectedAlbum;
        if (album == null || album.Tracks.Count == 0)
            return;
        var next = _trackIndex + delta;
        if (next < 0)
            next = album.Tracks.Count - 1;
        if (next >= album.Tracks.Count)
            next = 0;
        _trackIndex = next;
        BindSelection();
    }

    void SelectAlbum(int index, FocusZone zone)
    {
        _albumIndex = index;
        _trackIndex = 0;
        SetZone(zone);
        BindSelection();
    }

    void SetZone(FocusZone zone)
    {
        if (zone == FocusZone.Tracks && (SelectedAlbum == null || SelectedAlbum.Tracks.Count == 0))
            zone = FocusZone.Albums;
        _zone = zone;
    }

    void Rebuild(bool jumpToStart)
    {
        var previous = SelectedAlbum;
        var previousTrack = _trackIndex;
        var letter = Letters[_letterIndex];
        IEnumerable<Album> query = _library.Albums;
        if (letter != '*')
        {
            query = query.Where(album =>
                Palette.Initial(_mode == BrowseMode.ByArtist ? album.Artist : album.Title) == letter);
        }

        var ordered = _mode == BrowseMode.ByArtist
            ? query.OrderBy(album => album.Artist, StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(album => album.Title, StringComparer.CurrentCultureIgnoreCase)
            : query.OrderBy(album => album.Title, StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(album => album.Artist, StringComparer.CurrentCultureIgnoreCase);

        _visible.Clear();
        _visible.AddRange(ordered);

        if (jumpToStart || previous == null)
            _albumIndex = _visible.Count > 0 ? 0 : -1;
        else
        {
            var kept = _visible.FindIndex(album => album.Id == previous.Id);
            _albumIndex = kept >= 0 ? kept : _visible.Count > 0 ? 0 : -1;
        }

        var sameAlbum = SelectedAlbum?.Id == previous?.Id;
        _trackIndex = sameAlbum ? previousTrack : 0;
        if (SelectedAlbum == null || SelectedAlbum.Tracks.Count == 0)
            _trackIndex = 0;
        else
            _trackIndex = Math.Clamp(_trackIndex, 0, SelectedAlbum.Tracks.Count - 1);

        _carousel.Index = _letterIndex;
        _carousel.Caption = _mode == BrowseMode.ByArtist ? "ARTISTAS" : "ÁLBUMES";
        _carousel.Matches = _visible.Count;
        BindSelection();
    }

    void BindSelection()
    {
        var album = SelectedAlbum;
        _matrix.SetAlbums(_visible);
        _matrix.SelectedIndex = _albumIndex;
        _matrix.ZoneActive = _zone == FocusZone.Albums;
        _tracks.Album = album;
        _tracks.SelectedIndex = album == null || album.Tracks.Count == 0 ? -1 : _trackIndex;
        _tracks.SetTracks(album?.Tracks ?? []);
        _tracks.ZoneActive = _zone == FocusZone.Tracks;
        _tracks.NowPlaying = PlayingTrackIfVisible();
        _tracks.EnsureVisible();
        _carousel.Invalidate();
        Invalidate(new Rectangle(0, 0, ClientSize.Width, _headerH + 4));
    }

    void PlaySelected()
    {
        var album = SelectedAlbum;
        if (album == null || album.Tracks.Count == 0)
            return;

        _trackIndex = Math.Clamp(_trackIndex, 0, album.Tracks.Count - 1);
        _queue.Clear();
        for (var i = _trackIndex; i < album.Tracks.Count; i++)
            _queue.Add(new QueueItem { Album = album, Track = album.Tracks[i] });
        _queuePos = 0;
        _error = null;
        StartQueue();
    }

    void StartQueue()
    {
        if (_queuePos < 0 || _queuePos >= _queue.Count)
            return;
        _error = _audio.Play(_queue[_queuePos].Track);
        _tracks.NowPlaying = PlayingTrackIfVisible();
        _tracks.Invalidate();
        PublishNow();
    }

    void OnAudioFinished()
    {
        if (IsDisposed)
            return;
        try
        {
            BeginInvoke(AdvanceQueue);
        }
        catch (InvalidOperationException)
        {
            // The form is closing.
        }
    }

    void AdvanceQueue()
    {
        if (_queuePos + 1 < _queue.Count)
        {
            _queuePos++;
            StartQueue();
            return;
        }

        PublishNow();
    }

    bool IsQueued(Track track)
    {
        for (var i = _queuePos + 1; i < _queue.Count; i++)
        {
            if (ReferenceEquals(_queue[i].Track, track))
                return true;
        }

        return false;
    }

    Track? PlayingTrackIfVisible()
    {
        if (_queuePos < 0 || _queuePos >= _queue.Count)
            return null;
        var item = _queue[_queuePos];
        return SelectedAlbum?.Id == item.Album.Id ? item.Track : null;
    }

    void PublishNow(float? glow = null)
    {
        QueueItem? current = _queuePos >= 0 && _queuePos < _queue.Count ? _queue[_queuePos] : null;
        QueueItem? next = current != null && _queuePos + 1 < _queue.Count ? _queue[_queuePos + 1] : null;
        var duration = current?.Track.Duration ?? TimeSpan.Zero;
        if (_audio.Length > TimeSpan.Zero)
            duration = _audio.Length;

        _now.State = new PlaybackView
        {
            Title = current?.Track.Title ?? "Silencio",
            Artist = current?.Track.Artist ?? "Elige un álbum, entra a las pistas y pulsa Enter",
            Album = current?.Album.Title ?? "",
            Cover = current?.Album.Cover,
            Position = current == null ? TimeSpan.Zero : _audio.Position,
            Duration = duration,
            Active = current != null && (_audio.IsPlaying || _audio.IsPaused),
            Paused = _audio.IsPaused,
            Next = next?.Track.Title ?? "",
            QueueLeft = Math.Max(0, _queue.Count - _queuePos - 1),
            Demo = current?.Track.IsDemo == true,
            Status = _error ?? "",
            Phase = _phase,
            Glow = glow ?? (0.5f + 0.5f * MathF.Sin(_phase))
        };
        _now.Invalidate();
    }

    static void DrawChromeButton(Graphics graphics, Rectangle bounds, string text, Color color)
    {
        if (bounds.Width < 8)
            return;
        var rect = new RectangleF(bounds.X, bounds.Y, bounds.Width, bounds.Height);
        Palette.FillRound(graphics, rect, 12, Color.FromArgb(255, 16, 12, 26));
        Palette.GlowRound(graphics, rect, 12, color, 0.85f, true);
        using var brush = new SolidBrush(Palette.Ink);
        graphics.DrawString(text, Palette.BodyBold, brush, rect, Palette.Center);
    }
}
