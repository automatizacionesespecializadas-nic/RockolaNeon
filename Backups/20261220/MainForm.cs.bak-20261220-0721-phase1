using System.Text.Json;
using RockolaNeon.Models;
using RockolaNeon.Services;
using RockolaNeon.Ui;

namespace RockolaNeon;

sealed class MainForm : Form, IMessageFilter
{
    const int TrackNavigationPauseSeconds = 5;
    static readonly object TroubleshootingLogSync = new();
    LicenseRuntimeSnapshot _licenseStatus = new(LicenseRuntimeState.Invalid, "LICENCIAMIENTO", "Estado pendiente", false, TimeSpan.Zero, null);
    DateTime _lastLicenseRefreshUtc = DateTime.MinValue;

    LibraryLoad _library;
    readonly RockolaDatabase _database;
    RockolaSettings _settings;
    readonly AudioEngine _audio = new();
    readonly AlbumMatrixControl _matrix = new();
    readonly TrackListControl _tracks = new();
    VideoOutputForm? _videoOutput;
    DigitalSignageOutputForm? _digitalSignageOutput;
    DigitalSignageSettings _digitalSignageSettings = DigitalSignageService.LoadSettings();
    DateTime _lastSignageRefresh = DateTime.MinValue;
    DateTime _lastSignageSettingsReload = DateTime.MinValue;
    readonly NowPlayingControl _now = new();
    Form? _noticePopup;
    readonly VirtualSearchControl _virtualSearch = new();
    readonly AlbumCarouselControl _albumCarousel = new();
    readonly System.Windows.Forms.Timer _arrowHoldTimer;
    readonly System.Windows.Forms.Timer _secretExitTimer;
    readonly List<Keys> _secretExitPending = [];
    readonly HashSet<Keys> _secretExitPressed = [];
    static readonly Keys[] SecretExitSequence = [Keys.Right, Keys.Right, Keys.Left, Keys.Left, Keys.Up, Keys.Down, Keys.Enter];
    static readonly Keys[] MaintenanceSequence = [Keys.Right, Keys.Left, Keys.Up, Keys.Down, Keys.Enter];
    DateTime _secretExitStarted;
    Keys _heldArrow;
    bool _longArrowTriggered;
    bool _carouselSkin;
    readonly System.Windows.Forms.Timer _timer;
    readonly List<Album> _visible = [];
    readonly List<QueueItem> _queue = [];
    readonly List<QueueItem> _priorityQueue = [];
    QueueItem? _currentPriority;
    int _credits;
    readonly SemaphoreSlim _durationRepairGate = new(1, 1);
    bool _idleAlbumDisplayActive;
    QueueItem? _randomItem;
    QueueItem? _startingQueueItem;
    DateTime _lastUserActivity = DateTime.UtcNow;
    DateTime _lastIdleAlbumShuffle = DateTime.UtcNow;
    DateTime _lastTrackNavigation = DateTime.MinValue;
    DateTime _lastIdleRandomAttempt = DateTime.MinValue;
    DateTime _lastIdleDiagnostic = DateTime.MinValue;
    int _totalTracks;
    int _totalArtists;
    QueueItem? _playbackPanelCurrentItem;
    QueueItem? _playbackPanelNextItem;
    DateTime _playbackPanelSwitchAt = DateTime.UtcNow.AddSeconds(10);
    bool _showNextPlaybackPanel;

    sealed record PersistedQueueItem(
        string AlbumTitle, string AlbumArtist, string TrackTitle, string TrackArtist,
        string? FilePath, bool IsVideo, int Cost, string Category, bool IsPriority, bool Charged);

    sealed record PersistedPlaybackSession(
        PersistedQueueItem Current,
        List<PersistedQueueItem> NormalPending,
        List<PersistedQueueItem> PriorityPending);

    BrowseMode _mode = BrowseMode.ByArtist;
    FocusZone _zone = FocusZone.Albums;
    int _albumIndex;
    int _trackIndex;
    int _queuePos = -1;
    int _headerH = 88;
    float _phase;
    bool _overlay;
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
        Deactivate += (_, _) => ResetArrowState();
        Activated += (_, _) =>
        {
            RefreshCreditsFromDatabase();
            BindSelection();
        };

        _database = new RockolaDatabase();
        _settings = _database.LoadSettings();
        _credits = _settings.Credits;
        _licenseStatus = LicenseRuntimeService.GetSnapshot(forceRefresh: true);
        _lastLicenseRefreshUtc = DateTime.UtcNow;
        // Primero recuperar el catálogo SQLite: no escanear carpetas ni leer cabeceras
        // multimedia si ya existe un catálogo persistido.
        var cachedAlbums = _database.LoadCatalog();
        if (cachedAlbums.Count > 0)
        {
            // No calcular duraciones durante el arranque: abrir el catálogo cacheado debe ser inmediato.
            // La reparación se hará fuera del camino crítico de carga.
            var catalogFolder = !string.IsNullOrWhiteSpace(_settings.MusicFolderPath)
                ? _settings.MusicFolderPath
                : MusicLibrary.ResolveFolder();
            // Las portadas no se guardan en SQLite: se recuperan desde la carpeta
            // del álbum usando las rutas ya registradas, sin leer metadatos multimedia.
            foreach (var album in cachedAlbums)
                album.Cover = MusicLibrary.LoadCatalogCover(catalogFolder, album);

            _library = new LibraryLoad
            {
                Albums = cachedAlbums,
                Folder = catalogFolder,
                IsDemo = cachedAlbums.All(album => album.IsDemo)
            };
        }
        else if (_database.WasCatalogExplicitlyCleared())
        {
            // Una base vacía por decisión del usuario debe permanecer vacía al reiniciar.
            // No volver a recorrer la carpeta musical hasta que el usuario importe manualmente.
            var catalogFolder = !string.IsNullOrWhiteSpace(_settings.MusicFolderPath)
                ? _settings.MusicFolderPath
                : MusicLibrary.ResolveFolder();
            _library = new LibraryLoad
            {
                Albums = [],
                Folder = catalogFolder,
                IsDemo = false,
                Skipped = 0
            };
        }
        else
        {
            // Solo el primer inicio requiere descubrir archivos automáticamente.
            _library = MusicLibrary.Load(_settings.MusicFolderPath);
            if (!_library.IsDemo && _library.Albums.Count > 0)
                _database.SyncCatalog(_library.Albums);
        }

        // Mantener persistida la carpeta efectiva sin reconstruir el catálogo.
        if (!string.Equals(_settings.MusicFolderPath, _library.Folder, StringComparison.OrdinalIgnoreCase))
        {
            _database.SaveMusicFolderPath(_library.Folder);
            _settings = _settings with { MusicFolderPath = _library.Folder };
        }
        _matrix.CompanyName = _settings.CompanyName;
        _matrix.VenueName = _settings.VenueName;
        _albumCarousel.CompanyName = _settings.CompanyName;
        _albumCarousel.VenueName = _settings.VenueName;
        _totalTracks = _library.Albums.Sum(album => album.Tracks.Count);
        _totalArtists = _library.Albums
            .Select(album => album.Artist?.Trim())
            .Where(artist => !string.IsNullOrWhiteSpace(artist))
            .Distinct(StringComparer.CurrentCultureIgnoreCase)
            .Count();
        _audio.Finished += OnAudioFinished;
        _audio.Started += OnAudioStarted;
        _audio.PromotionalVideoFinished += OnPromotionalVideoFinished;

        _virtualSearch.SetCatalog(_library.Albums);
        _virtualSearch.Visible = false;
        _virtualSearch.CloseRequested += HideOverlay;
        _virtualSearch.TrackChosen += (album, trackIndex) =>
        {
            var index = _visible.FindIndex(item => item.Id == album.Id);
            if (index >= 0)
            {
                SelectAlbum(index, FocusZone.Tracks);
                _trackIndex = Math.Clamp(trackIndex, 0, Math.Max(0, album.Tracks.Count - 1));
                BindSelection();
                HideOverlay();
                EnqueueSelectedTrack();
            }
        };
        _albumCarousel.Visible = false;
        _albumCarousel.AlbumSelected += (_, index) =>
        {
            RegisterUserActivity();
            SelectAlbum(index, FocusZone.Tracks);
        };
        Controls.Add(_matrix);
        Controls.Add(_tracks);
        Controls.Add(_now);
        Controls.Add(_virtualSearch);
        Controls.Add(_albumCarousel);

        // Cualquier clic dentro de las superficies de la rockola interrumpe
        // inmediatamente la reproducción ambiental.
        _matrix.MouseDown += (_, _) => RegisterUserActivity();
        _albumCarousel.MouseDown += (_, _) => RegisterUserActivity();
        _tracks.MouseDown += (_, _) => RegisterUserActivity();
        _now.MouseDown += (_, _) => RegisterUserActivity();
        _virtualSearch.MouseDown += (_, _) => RegisterUserActivity();

        _matrix.ItemClicked += (_, index) =>
        {
            RegisterUserActivity();
            SelectAlbum(index, FocusZone.Albums);
        };
        _matrix.ItemDoubleClicked += (_, index) =>
        {
            RegisterUserActivity();
            SelectAlbum(index, FocusZone.Tracks);
        };
        _matrix.WheelStep += (_, delta) =>
        {
            RegisterUserActivity();
            SetZone(FocusZone.Albums);
            MoveAlbum(delta);
        };

        _tracks.ItemClicked += (_, index) =>
        {
            RegisterUserActivity();
            _trackIndex = index;
            SetZone(FocusZone.Tracks);
            BindSelection();
        };
        _tracks.ItemDoubleClicked += (_, index) =>
        {
            RegisterUserActivity();
            _trackIndex = index;
            SetZone(FocusZone.Tracks);
            EnqueueSelectedTrack();
        };
        _tracks.WheelStep += (_, delta) =>
        {
            RegisterUserActivity();
            SetZone(FocusZone.Tracks);
            MoveTrack(delta);
        };
        _tracks.IsQueued = IsQueued;

        _secretExitTimer = new System.Windows.Forms.Timer { Interval = 3000 };
        _secretExitTimer.Tick += (_, _) => FlushSecretExitSequence();

        _arrowHoldTimer = new System.Windows.Forms.Timer { Interval = 1000 };
        _arrowHoldTimer.Tick += (_, _) =>
        {
            _arrowHoldTimer.Stop();
            if (_heldArrow is Keys.Left or Keys.Right)
            {
                _longArrowTriggered = true;
                OpenVirtualSearch();
            }
        };

        _timer = new System.Windows.Forms.Timer { Interval = 33 };
        _timer.Tick += (_, _) => Animate();
        Rebuild(jumpToStart: true);
    }

    Album? SelectedAlbum => _albumIndex >= 0 && _albumIndex < _visible.Count ? _visible[_albumIndex] : null;

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        WriteIdlePlaybackDiagnostic(
            $"INICIO_DIAGNOSTICO; reposo_configurado={_settings.IdleRandomMinutes}min; " +
            $"archivo={Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RockolaNeon", "idle-playback.log")}");
        var screen = Screen.PrimaryScreen ?? Screen.AllScreens[0];
        Bounds = screen.Bounds;
        LayoutChrome();
        Application.AddMessageFilter(this);
        // OnLoad ya tiene un handle válido para los callbacks asíncronos de audio.
        RestorePlaybackSession();
        RefreshLicenseRuntime(force: true);
        StartDurationRepair();
        RefreshDigitalSignageOutput(force: true);
        _timer.Start();
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        LayoutChrome();
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        Application.RemoveMessageFilter(this);
        _timer.Stop();
        _timer.Dispose();
        _arrowHoldTimer.Stop();
        _arrowHoldTimer.Dispose();
        _secretExitTimer.Stop();
        _secretExitTimer.Dispose();
        _digitalSignageOutput?.StopOutput();
        _digitalSignageOutput = null;
        HideVideoOutput();
        _audio.Dispose();
        _library.DisposeCovers();
        base.OnFormClosed(e);
    }

    public bool PreFilterMessage(ref Message m)
    {
        // Filtro de la base funcional: aceptar la ventana principal o la salida de video.
        // No resolver el HWND: VLC puede entregar mensajes desde ventanas nativas sin Control WinForms.
        var activeForm = Form.ActiveForm;
        if (!Visible || (!ContainsFocus && activeForm != _videoOutput) ||
            m.Msg is not (0x0100 or 0x0101 or 0x0104 or 0x0105))
            return false;

        var key = (Keys)(int)m.WParam & Keys.KeyCode;
        if (key is not (Keys.Left or Keys.Right or Keys.Up or Keys.Down))
            return false;

        if (m.Msg is 0x0101 or 0x0105)
        {
            ReleaseArrow(key);
            return true;
        }

        RegisterUserActivity(restoreIdleDisplay: key is not (Keys.Left or Keys.Right) || _overlay || _carouselSkin);
        HandleArrowKey(key);
        return true;
    }

    void HandleArrowKey(Keys key)
    {
        // El buscador tiene su propio foco de navegación: sus flechas nunca
        // deben entrar en los atajos secretos ni alterar álbum/canción.
        if (_overlay)
        {
            _virtualSearch.HandleArrow(key);
            return;
        }

        if (_longArrowTriggered && key == _heldArrow)
            return;

        if (HandleSecretSequenceKey(key))
            return;

        if (key is Keys.Left or Keys.Right)
        {
            if (_heldArrow != key)
            {
                _heldArrow = key;
                _longArrowTriggered = false;
                _arrowHoldTimer.Stop();
                _arrowHoldTimer.Start();
                _lastTrackNavigation = DateTime.UtcNow;
                if (!_overlay)
                {
                    // Durante la rotación automática, conservar el orden visual
                    // para que la flecha derecha desde la posición 1 vaya a la 2.
                    SetZone(FocusZone.Albums);
                    MoveAlbum(key == Keys.Left ? -1 : 1);
                }
            }
            return;
        }

        // Arriba/abajo siempre recorren las canciones del álbum seleccionado.
        _lastTrackNavigation = DateTime.UtcNow;
        SetZone(FocusZone.Tracks);
        MoveTrack(key == Keys.Up ? -1 : 1);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        var key = keyData & Keys.KeyCode;
        RegisterUserActivity(restoreIdleDisplay: key is not (Keys.Left or Keys.Right) || _overlay || _carouselSkin);
        var control = (keyData & Keys.Control) == Keys.Control;
        if (_overlay)
        {
            switch (key)
            {
                case Keys.Enter: _virtualSearch.Activate(); return true;
                case Keys.Escape: HideOverlay(); return true;
                case Keys.Back: _virtualSearch.Backspace(); return true;
                case Keys.Space: _virtualSearch.Append(" "); return true;
                case Keys.A: case Keys.B: case Keys.C: case Keys.D: case Keys.E: case Keys.F:
                case Keys.G: case Keys.H: case Keys.I: case Keys.J: case Keys.K: case Keys.L:
                case Keys.M: case Keys.N: case Keys.O: case Keys.P: case Keys.Q: case Keys.R:
                case Keys.S: case Keys.T: case Keys.U: case Keys.V: case Keys.W: case Keys.X:
                case Keys.Y: case Keys.Z:
                    _virtualSearch.Append(key.ToString()); return true;
                case Keys.D0: case Keys.D1: case Keys.D2: case Keys.D3: case Keys.D4:
                case Keys.D5: case Keys.D6: case Keys.D7: case Keys.D8: case Keys.D9:
                    _virtualSearch.Append(((int)key - (int)Keys.D0).ToString()); return true;
                case Keys.Oemcomma: _virtualSearch.Append(","); return true;
                case Keys.OemPeriod: _virtualSearch.Append("."); return true;
                case Keys.OemMinus: _virtualSearch.Append("-"); return true;
                case Keys.Oemtilde: _virtualSearch.Append("Ñ"); return true;
            }
        }
        var isArrow = key is Keys.Left or Keys.Right or Keys.Up or Keys.Down;
        if (!isArrow && (keyData & Keys.Modifiers) == Keys.None && HandleSecretSequenceKey(key))
            return true;
        switch (key)
        {
            case Keys.Left:
            case Keys.Right:
            case Keys.Up:
            case Keys.Down:
                HandleArrowKey(key);
                return true;
            case Keys.F1:
                ToggleMode();
                return true;
            case Keys.F2:
                ToggleSkin();
                return true;
            case Keys.Tab:
                SetZone(_zone == FocusZone.Albums ? FocusZone.Tracks : FocusZone.Albums);
                BindSelection();
                return true;
            case Keys.Enter:
                if (_overlay)
                    HideOverlay();
                else if (_zone == FocusZone.Albums)
                {
                    // El primer ENTER sobre un álbum solicita su primera pista,
                    // que ya está seleccionada automáticamente en la lista.
                    SetZone(FocusZone.Tracks);
                    BindSelection();
                    EnqueueSelectedTrack();
                }
                else
                    EnqueueSelectedTrack();
                BindSelection();
                return true;
            case Keys.Escape:
                if (_overlay)
                    HideOverlay();
                else if (_zone == FocusZone.Tracks)
                    SetZone(FocusZone.Albums);
                BindSelection();
                return true;
            case Keys.Add:
            case Keys.Oemplus:
                AddCredit();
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

    protected override bool ProcessKeyPreview(ref Message m)
    {
        // Recibe la liberación aunque el foco esté dentro de un control hijo.
        if (m.Msg is 0x0101 or 0x0105)
            ReleaseArrow((Keys)(int)m.WParam & Keys.KeyCode);
        return base.ProcessKeyPreview(ref m);
    }

    protected override void OnKeyUp(KeyEventArgs e)
    {
        _secretExitPressed.Remove(e.KeyCode);
        base.OnKeyUp(e);
        ReleaseArrow(e.KeyCode);
    }

    void ReleaseArrow(Keys key)
    {
        _secretExitPressed.Remove(key);
        if (key is Keys.Up or Keys.Down or Keys.Left or Keys.Right)
        {
            var releasedAt = DateTime.UtcNow;
            _lastTrackNavigation = releasedAt;
            // La pausa de rotación debe contarse desde que termina la interacción,
            // no solo desde la primera pulsación de la flecha.
            _lastUserActivity = releasedAt;
        }

        if (key != _heldArrow)
            return;

        _arrowHoldTimer.Stop();
        // Solo cuando el buscador A-Z está abierto, el toque corto cambia la letra.
        _heldArrow = Keys.None;
        _longArrowTriggered = false;
    }

    void ResetArrowState()
    {
        // Si Windows cambia la ventana activa antes de enviar WM_KEYUP,
        // evitamos dejar una flecha horizontal bloqueada permanentemente.
        _arrowHoldTimer.Stop();
        _heldArrow = Keys.None;
        _longArrowTriggered = false;
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        RegisterUserActivity();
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

        var logoX = 28f;
        var logoY = 10f;
        var logoHeight = 48f;
        var logoWord = graphics.MeasureString("ROCKOLA", Palette.Logo).Width;
        DrawNeonText(graphics, "ROCKOLA", Palette.Logo, Palette.Cyan,
            new RectangleF(logoX, logoY, logoWord + 4, logoHeight));
        DrawNeonText(graphics, "NEON", Palette.Logo, Palette.Magenta,
            new RectangleF(logoX + logoWord - 3, logoY, graphics.MeasureString("NEON", Palette.Logo).Width + 8, logoHeight));
        using (var licenseFont = Palette.FontOf("Bahnschrift", 9f, FontStyle.Bold))
        {
            var licenseColor = _licenseStatus.State switch
            {
                LicenseRuntimeState.Trial or LicenseRuntimeState.Active => Palette.Green,
                LicenseRuntimeState.Grace => Color.Orange,
                _ => Palette.Magenta
            };
            DrawNeonText(graphics, _licenseStatus.Label, licenseFont, licenseColor,
                new RectangleF(logoX, 59, 300, 20));
        }

        var countersLeft = logoX + logoWord + graphics.MeasureString("NEON", Palette.Logo).Width + 34f;
        var countersRight = _modeRect.Left - 22f;
        var countersWidth = Math.Max(0f, countersRight - countersLeft);
        var counterWidth = countersWidth / 3f;
        using var counterFont = Palette.FontOf("Bahnschrift", 18f, FontStyle.Bold);
        using var labelFont = Palette.FontOf("Bahnschrift", 9f, FontStyle.Bold);
        var counterValues = new[]
        {
            (_totalArtists.ToString("D4"), "ARTISTAS", Palette.Cyan),
            (_library.Albums.Count.ToString("D4"), "ÁLBUMES", Palette.Magenta),
            (_totalTracks.ToString("D5"), "CANCIONES", Palette.Green)
        };
        for (var i = 0; i < counterValues.Length; i++)
        {
            var item = counterValues[i];
            // La etiqueta ocupa la línea superior y el contador toda la inferior;
            // así los cinco dígitos nunca compiten por el ancho con el texto.
            var bounds = new RectangleF(countersLeft + i * counterWidth, 8, counterWidth, 56);
            DrawNeonText(graphics, item.Item2, labelFont, item.Item3,
                new RectangleF(bounds.X + 2, bounds.Y, bounds.Width - 4, 18));
            DrawNeonText(graphics, item.Item1, counterFont, item.Item3,
                new RectangleF(bounds.X + 2, bounds.Y + 17, bounds.Width - 4, 34));
        }

        var mode = _mode == BrowseMode.ByArtist ? "POR ARTISTA" : "POR ÁLBUM";
        DrawChromeButton(graphics, _modeRect, $"{mode}    F1", Palette.Cycle(_phase));
        DrawChromeButton(graphics, _exitRect, "SALIR", Palette.Magenta);

    }

    void LayoutChrome()
    {
        if (ClientSize.Width < 320 || ClientSize.Height < 240)
            return;

        _headerH = Math.Max(112, (int)(ClientSize.Height * 0.105));
        var gap = Math.Max(14, ClientSize.Width / 100);
        var top = _headerH + gap / 2;
        var panels = ClientSize.Width - gap * 3;
        var leftW = (int)Math.Round(panels * 0.60);
        var rightW = panels - leftW;
        var rightX = gap + leftW + gap;
        var nowH = Math.Clamp((int)(ClientSize.Height * 0.20), 136, 210);
        var bottom = ClientSize.Height - gap;
        _matrix.Bounds = new Rectangle(gap, top, leftW, bottom - top);
        _matrix.Visible = !_carouselSkin;
        _albumCarousel.Bounds = new Rectangle(gap, top, leftW, bottom - top);
        _albumCarousel.Visible = _carouselSkin;
        _now.Bounds = new Rectangle(rightX, bottom - nowH, rightW, nowH);
        var rightAvailable = Math.Max(100, _now.Top - top - gap);
        _tracks.Bounds = new Rectangle(rightX, top, rightW, rightAvailable);

        // Buscador amplio y centrado, conservando márgenes adaptables en cualquier resolución.
        var searchW = Math.Min(1700, ClientSize.Width - 40);
        var searchH = Math.Min(1000, ClientSize.Height - 40);
        _virtualSearch.Bounds = new Rectangle((ClientSize.Width - searchW) / 2, (ClientSize.Height - searchH) / 2, searchW, searchH);
        _modeRect = new Rectangle(ClientSize.Width - 390, 18, 230, 42);
        _exitRect = new Rectangle(ClientSize.Width - 140, 18, 108, 42);
        if (_overlay)
            _virtualSearch.BringToFront();
        else if (_carouselSkin)
            _albumCarousel.BringToFront();
        Invalidate();
    }

    void RefreshLicenseRuntime(bool force = false)
    {
        var now = DateTime.UtcNow;
        if (!force && now - _lastLicenseRefreshUtc < TimeSpan.FromSeconds(1))
            return;

        var previous = _licenseStatus;
        _licenseStatus = LicenseRuntimeService.GetSnapshot(forceRefresh: force);
        _lastLicenseRefreshUtc = now;

        if (!_licenseStatus.AllowsPlayback)
        {
            if (_audio.IsPlaying || _audio.IsPaused)
            {
                if (_audio.IsPromotionalVideo)
                    _audio.StopPromotionalVideo();
                else
                    _audio.Stop();

                if (CurrentItem != null)
                    SavePlaybackSession();
                HideVideoOutput();
                RefreshDigitalSignageOutput(force: true);
            }

            _startingQueueItem = null;
            if (_randomItem != null)
            {
                WritePlaybackLog($"DETENIDA_POR_LICENCIA; origen=FREE; pista={_randomItem.Track.Title};");
                _randomItem = null;
            }

            _error = _licenseStatus.Message;
            PublishNow();
        }
        else if (!previous.AllowsPlayback && CurrentItem != null &&
            !_audio.IsPlaying && !_audio.IsPaused)
        {
            _error = null;
            StartQueue();
        }

        Invalidate(new Rectangle(0, 0, ClientSize.Width, _headerH + 4));
    }

    void Animate()
    {
        _phase += 0.075f;
        RefreshLicenseRuntime();
        TryStartIdlePlayback();
        ShuffleIdleAlbums();
        RefreshDigitalSignageOutput();
        var glow = 0.5f + 0.5f * MathF.Sin(_phase);
        _matrix.Phase = _phase;
        _matrix.Credits = AvailableCredits;
        _tracks.Phase = _phase;
        _virtualSearch.Phase = _phase;
        _albumCarousel.Phase = _phase;
        _albumCarousel.Credits = AvailableCredits;
        _matrix.ZoneActive = _zone == FocusZone.Albums;
        _tracks.ZoneActive = _zone == FocusZone.Tracks;
        if (_carouselSkin) _albumCarousel.Invalidate(); else _matrix.Invalidate();
        _tracks.Invalidate();
        if (_virtualSearch.Visible) _virtualSearch.Invalidate();
        UpdatePlaybackPanelRotation();
        PublishNow(glow);
        Invalidate(new Rectangle(0, 0, ClientSize.Width, _headerH + 4));
    }

    void ShuffleIdleAlbums()
    {
        // La rotación es independiente de la reproducción: la música y las colas
        // no deben detener el cambio visual de álbumes.
        if (_visible.Count == 0)
        {
            RestoreIdleAlbumDisplay();
            return;
        }

        // La rotación solo vuelve cuando no hay interacción reciente y vence el intervalo configurado.
        var now = DateTime.UtcNow;
        var shuffleSeconds = Math.Clamp(_settings.IdleAlbumShuffleSeconds, 1, 60);
        // Cualquier interacción reciente (flechas, buscador, toque o clic) suspende la
        // rotación. Así el temporizador visual nunca compite con la selección manual.
        if ((now - _lastUserActivity).TotalSeconds < TrackNavigationPauseSeconds ||
            (now - _lastIdleAlbumShuffle).TotalSeconds < shuffleSeconds)
            return;

        _lastIdleAlbumShuffle = now;
        _idleAlbumDisplayActive = true;

        if (_carouselSkin)
        {
            if (_visible.Count <= 1)
                return;

            var next = _albumIndex;
            while (next == _albumIndex)
                next = Random.Shared.Next(_visible.Count);

            // El álbum centrado es la selección real: actualiza también su lista de canciones.
            _albumIndex = next;
            _trackIndex = 0;
            BindSelection();
            return;
        }

        // El primer espacio de la matriz es el selector fijo. El álbum que cae
        // allí se convierte en la selección real y sincroniza la lista de canciones.
        var indices = Enumerable.Range(0, _visible.Count).ToArray();
        for (var i = indices.Length - 1; i > 0; i--)
        {
            var j = Random.Shared.Next(i + 1);
            (indices[i], indices[j]) = (indices[j], indices[i]);
        }

        var display = indices.Take(Math.Min(4, indices.Length)).ToArray();
        if (display.Length == 0)
            return;

        _albumIndex = display[0];
        _trackIndex = 0;
        _matrix.SetRandomDisplayIndices(display);
        BindSelection();
    }

    void RestoreIdleAlbumDisplay()
    {
        _idleAlbumDisplayActive = false;
        _matrix.UseCatalogOrder();
        _matrix.SelectedIndex = _albumIndex;
        _albumCarousel.SelectedIndex = _albumIndex;
    }

    void ToggleSkin()
    {
        _carouselSkin = !_carouselSkin;
        _matrix.Visible = !_carouselSkin;
        _albumCarousel.Visible = _carouselSkin;
        _virtualSearch.Visible = false;
        _overlay = false;
        BindSelection();
        LayoutChrome();
    }

    void ToggleMode()
    {
        _mode = _mode == BrowseMode.ByArtist ? BrowseMode.ByAlbum : BrowseMode.ByArtist;
        Rebuild(jumpToStart: false);
    }

    void OpenVirtualSearch()
    {
        if (_overlay) return;
        RegisterUserActivity();
        _overlay = true;
        _virtualSearch.Open();
        _virtualSearch.BringToFront();
    }

    void HideOverlay()
    {
        RegisterUserActivity();
        _overlay = false;
        _virtualSearch.Visible = false;

        if (_carouselSkin)
            _albumCarousel.BringToFront();
        else
            _matrix.BringToFront();
    }

    bool HandleSecretSequenceKey(Keys key)
    {
        // Las flechas se procesan inmediatamente; la detección de atajos no bloquea navegación ni pulsación larga.
        if (_secretExitPressed.Contains(key)) return false;
        if (_secretExitPending.Count > 0 && (DateTime.UtcNow - _secretExitStarted).TotalMilliseconds >= 3000)
            FlushSecretExitSequence();

        var candidates = new[] { SecretExitSequence, MaintenanceSequence };
        var next = _secretExitPending.Count;
        var matches = candidates.Any(sequence => sequence.Length > next &&
            sequence.Take(next).SequenceEqual(_secretExitPending) && sequence[next] == key);
        if (!matches)
        {
            FlushSecretExitSequence();
            if (key != Keys.Right) return false;
            _secretExitStarted = DateTime.UtcNow; _secretExitTimer.Start();
            _secretExitPending.Add(key); _secretExitPressed.Add(key);
            return false;
        }
        if (next == 0) { _secretExitStarted = DateTime.UtcNow; _secretExitTimer.Start(); }
        _secretExitPending.Add(key); _secretExitPressed.Add(key);
        var completed = candidates.FirstOrDefault(sequence => sequence.Length == _secretExitPending.Count && sequence.SequenceEqual(_secretExitPending));
        if (completed == null) return false;
        var elapsed = (DateTime.UtcNow - _secretExitStarted).TotalMilliseconds;
        _secretExitTimer.Stop(); _secretExitPending.Clear(); _secretExitPressed.Clear();
        if (elapsed >= 3000) return false;
        if (completed.SequenceEqual(MaintenanceSequence)) OpenMaintenance(); else Close();
        return true;
    }

    void FlushSecretExitSequence()
    {
        _secretExitTimer.Stop(); _secretExitPending.Clear(); _secretExitPressed.Clear();
    }

    async void OpenMaintenance()
    {
        RefreshLicenseRuntime(force: true);
        // SQLite es la fuente de verdad: no volver a guardar un saldo en memoria obsoleto.
        RefreshCreditsFromDatabase();
        _timer.Stop();
        try
        {
            using var maintenance = new MaintenanceForm(_settings, _database);
            maintenance.CatalogCleared += (_, _) =>
            {
                // Actualizar la pantalla principal en el mismo instante de limpiar,
                // aunque Mantenimiento siga abierto en primer plano.
                _library.DisposeCovers();
                _library = new LibraryLoad
                {
                    Albums = [],
                    Folder = _settings.MusicFolderPath,
                    IsDemo = false,
                    Skipped = 0
                };
                _totalTracks = 0;
                _totalArtists = 0;
                Rebuild(jumpToStart: true);
            };
            maintenance.CreditsReset += (_, _) =>
            {
                // Leer el saldo recién confirmado en SQLite, no asumir que la memoria
                // y la base están sincronizadas.
                _credits = _database.LoadSettings().Credits;
                _settings = _settings with { Credits = _credits };
                RefreshCreditDisplays();
            };
            using var licenseWatchTimer = new System.Windows.Forms.Timer { Interval = 1000 };
            licenseWatchTimer.Tick += (_, _) => RefreshLicenseRuntime();
            licenseWatchTimer.Start();
            var maintenanceResult = maintenance.ShowDialog(this);
            licenseWatchTimer.Stop();
            RefreshLicenseRuntime(force: true);
            _digitalSignageSettings = DigitalSignageService.LoadSettings();
            RefreshDigitalSignageOutput(force: true);
            if (maintenanceResult != DialogResult.OK)
            {
                if (_licenseStatus.AllowsPlayback && CurrentItem != null && !_audio.IsPlaying && !_audio.IsPaused)
                    StartQueue();
                return;
            }
            var imported = maintenance.ImportedLibrary;
            if (imported != null)
            {
                var dbTimer = System.Diagnostics.Stopwatch.StartNew();
                try
                {
                    await Task.Run(() => _database.SyncCatalog(imported.Albums));
                    dbTimer.Stop();
                    RockolaNeon.Services.MusicLibrary.LogImportTiming(
                        "SQLITE_SYNC", dbTimer.ElapsedMilliseconds,
                        imported.Albums.Count, imported.Albums.Sum(album => album.Tracks.Count));
                }
                catch (Exception ex)
                {
                    imported.DisposeCovers();
                    MessageBox.Show(this, $"No se pudo guardar el nuevo catálogo. El anterior se conserva.\\n{ex.Message}",
                        "Error al guardar catálogo", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
                _library.DisposeCovers(); _library = imported;
                _totalTracks = _library.Albums.Sum(album => album.Tracks.Count);
                _totalArtists = _library.Albums.Select(album => album.Artist?.Trim())
                    .Where(artist => !string.IsNullOrWhiteSpace(artist)).Distinct(StringComparer.CurrentCultureIgnoreCase).Count();
            }
            // La base es la fuente de verdad tras cerrar el diálogo: evita que
            // un saldo antiguo en memoria vuelva a escribirse sobre el reset.
            _credits = _database.LoadSettings().Credits;
            _settings = maintenance.Settings with { Credits = _credits };
            _database.SaveSettings(_settings);
            RefreshCreditDisplays();
            _matrix.CompanyName = _settings.CompanyName; _matrix.VenueName = _settings.VenueName;
            _albumCarousel.CompanyName = _settings.CompanyName; _albumCarousel.VenueName = _settings.VenueName;
            if (imported != null || maintenance.CatalogWasCleared)
            {
                var rebuildTimer = System.Diagnostics.Stopwatch.StartNew();
                Rebuild(jumpToStart: true);
                rebuildTimer.Stop();
                if (imported != null)
                {
                    RockolaNeon.Services.MusicLibrary.LogImportTiming(
                        "UI_REBUILD", rebuildTimer.ElapsedMilliseconds,
                        _library.Albums.Count, _library.Albums.Sum(album => album.Tracks.Count));
                }
            }
            else BindSelection();

            if (imported != null)
                StartDurationRepair();
        }
        finally
        {
            _lastUserActivity = DateTime.UtcNow;
            if (!IsDisposed) _timer.Start();
        }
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

        // Mientras se muestra la matriz aleatoria, las flechas siguen el orden
        // visual de sus cuatro espacios y no el índice del catálogo original.
        if (!_carouselSkin && _idleAlbumDisplayActive &&
            _matrix.TryGetRandomDisplayNeighbor(_albumIndex, delta, out var visualNeighbor))
        {
            _albumIndex = visualNeighbor;
        }
        else
        {
            var current = _albumIndex < 0 ? 0 : _albumIndex;
            _albumIndex = ((current + delta) % _visible.Count + _visible.Count) % _visible.Count;
        }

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
        IEnumerable<Album> query = _library.Albums;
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

        _matrix.SetAlbums(_visible);
        _albumCarousel.SetAlbums(_visible);
        _virtualSearch.SetCatalog(_library.Albums);
        BindSelection();
    }

    void BindSelection()
    {
        var album = SelectedAlbum;
        if (!_idleAlbumDisplayActive)
            _matrix.UseCatalogOrder();
        _matrix.SelectedIndex = _albumIndex;
        _albumCarousel.SelectedIndex = _albumIndex;
        _matrix.ZoneActive = _zone == FocusZone.Albums;
        if (!ReferenceEquals(_tracks.Album, album))
        {
            _tracks.Album = album;
            _tracks.SetTracks(album?.Tracks ?? []);
        }
        _tracks.SelectedIndex = album == null || album.Tracks.Count == 0 ? -1 : _trackIndex;
        _tracks.ZoneActive = _zone == FocusZone.Tracks;
        _tracks.NowPlaying = PlayingTrackIfVisible();
        _tracks.EnsureVisible();
        _albumCarousel.Invalidate();
        Invalidate(new Rectangle(0, 0, ClientSize.Width, _headerH + 4));
    }

    void RegisterUserActivity(bool restoreIdleDisplay = true)
    {
        _lastUserActivity = DateTime.UtcNow;

        // La navegación horizontal conserva el orden visual aleatorio para que
        // la siguiente flecha avance al espacio contiguo que el usuario ve.
        // Las demás interacciones restauran el catálogo como antes.
        if (restoreIdleDisplay && _idleAlbumDisplayActive)
            RestoreIdleAlbumDisplay();
    }

    void AddCredit()
    {
        var newBalance = _credits + 1;
        try
        {
            _database.RegisterCreditTopUp(newBalance, _settings.PricePerCredit, _settings.BarOwnerPercent);
        }
        catch (Exception ex)
        {
            _error = $"NO SE PUDO REGISTRAR EL CRÉDITO · {ex.Message}";
            PublishNow();
            return;
        }

        _credits = newBalance;
        _settings = _settings with { Credits = _credits };
        WriteCreditLog($"CREDITO_AGREGADO; saldo_anterior={newBalance - 1}; saldo_nuevo={newBalance};");
        _error = null;
        RefreshCreditDisplays();
    }

    void EnqueueSelectedTrack()
    {
        RegisterUserActivity();
        if (!_licenseStatus.AllowsPlayback)
        {
            ShowTransientPopup(_licenseStatus.Message);
            return;
        }
        var album = SelectedAlbum;
        if (album == null || album.Tracks.Count == 0)
            return;

        _trackIndex = Math.Clamp(_trackIndex, 0, album.Tracks.Count - 1);
        var track = album.Tracks[_trackIndex];

        // La elegibilidad por crédito siempre se evalúa antes de cualquier otra condición.
        var normalCost = track.IsVideo ? _settings.NormalVideoCreditCost : _settings.NormalAudioCreditCost;
        var vipCost = track.IsVideo ? _settings.VipVideoCreditCost : _settings.VipAudioCreditCost;
        var availableCredits = AvailableCredits;
        var canNormal = availableCredits >= normalCost;
        var canVip = availableCredits >= vipCost;
        if (!canNormal && !canVip)
        {
            WriteCreditLog($"SOLICITUD_RECHAZADA; motivo=SALDO_INSUFICIENTE; pista=\"{track.Title}\"; disponibles={availableCredits}; normal={normalCost}; vip={vipCost};");
            ShowTransientPopup($"CRÉDITOS INSUFICIENTES · DISPONIBLES: {availableCredits} · NORMAL: {normalCost} · VIP: {vipCost}");
            return;
        }

        // Si tiene crédito suficiente para la modalidad, se valida el requisito adicional del video.
        if (track.IsVideo && !HasSecondaryScreen())
        {
            ShowTransientPopup("VIDEO / KARAOKE REQUIERE UNA PANTALLA CONECTADA");
            return;
        }

        using var confirmation = new TrackRequestForm(
            track.Title, track.Artist, track.MediaLabel, availableCredits, normalCost, vipCost);
        if (confirmation.ShowDialog(this) != DialogResult.OK)
            return;

        if (confirmation.IsVip)
            EnqueuePriority(album, track);
        else
            EnqueueNormalTrack(album, track);
    }

    void EnqueueNormalTrack(Album album, Track track)
    {
        var cost = track.IsVideo ? _settings.NormalVideoCreditCost : _settings.NormalAudioCreditCost;
        if (AvailableCredits < cost)
        {
            _error = $"CRÉDITOS INSUFICIENTES · ESTA PISTA REQUIERE {cost}";
            PublishNow();
            return;
        }

        var category = track.IsVideo ? "NormalVideo" : "NormalAudio";
        var queuedItem = new QueueItem
        {
            Album = album,
            Track = track,
            Cost = cost,
            Category = category
        };
        _queue.Add(queuedItem);
        WriteQueueLog($"SOLICITUD_NORMAL; {DescribeQueueItem(queuedItem)}; gratuita_activa={IsFreePlayback}; cola_vip={_priorityQueue.Count}; cola_normal={_queue.Count};");
        _error = null;
        SavePlaybackSession();

        if (CurrentItem == null && !IsFreePlayback)
        {
            _queuePos = 0;
            StartQueue();
        }
        else
        {
            PublishNow();
        }

        _tracks.Invalidate();
    }

    // Las solicitudes prioritarias se agregan después de la pista actual; nunca la interrumpen.
    public bool EnqueuePriority(Album album, Track track)
    {
        RegisterUserActivity();
        if (!_licenseStatus.AllowsPlayback)
        {
            ShowTransientPopup(_licenseStatus.Message);
            return false;
        }
        if (!album.Tracks.Contains(track))
            return false;

        var cost = track.IsVideo ? _settings.VipVideoCreditCost : _settings.VipAudioCreditCost;
        if (AvailableCredits < cost)
        {
            _error = $"CRÉDITOS INSUFICIENTES · SOLICITUD VIP REQUIERE {cost}";
            PublishNow();
            return false;
        }

        var category = track.IsVideo ? "VipVideo" : "VipAudio";
        var queuedItem = new QueueItem
        {
            Album = album,
            Track = track,
            IsPriority = true,
            Cost = cost,
            Category = category
        };
        _priorityQueue.Add(queuedItem);
        WriteQueueLog($"SOLICITUD_VIP; {DescribeQueueItem(queuedItem)}; gratuita_activa={IsFreePlayback}; cola_vip={_priorityQueue.Count}; cola_normal={_queue.Count};");
        _error = null;
        SavePlaybackSession();

        if (CurrentItem == null && !IsFreePlayback)
        {
            _currentPriority = _priorityQueue[0];
            _priorityQueue.RemoveAt(0);
            StartQueue();
        }
        else
        {
            PublishNow();
        }
        return true;
    }

    int ReservedCredits
    {
        get
        {
            var reserved = _currentPriority is { Charged: false } ? _currentPriority.Cost : 0;
            reserved += _priorityQueue.Where(item => !item.Charged).Sum(item => item.Cost);
            var firstPending = Math.Max(0, _queuePos);
            for (var i = firstPending; i < _queue.Count; i++)
                if (!_queue[i].Charged)
                    reserved += _queue[i].Cost;
            return reserved;
        }
    }

    void StartDurationRepair()
    {
        var albums = _library.Albums;
        if (albums.Count == 0 || albums.All(album => album.Tracks.All(track => track.Duration > TimeSpan.Zero)))
            return;

        _ = Task.Run(async () =>
        {
            await _durationRepairGate.WaitAsync().ConfigureAwait(false);
            var updated = 0;
            try
            {
                updated = MusicLibrary.RefreshMissingDurations(albums);
                if (updated > 0)
                    _database.UpdateMissingTrackDurations(albums);
            }
            catch (Exception ex)
            {
                MusicLibrary.LogImportTiming(
                    $"DURATION_REPAIR_ERROR type={ex.GetType().Name}; message={ex.Message}",
                    0, albums.Count, albums.Sum(album => album.Tracks.Count));
            }
            finally
            {
                _durationRepairGate.Release();
            }

            if (updated <= 0 || IsDisposed || !IsHandleCreated)
                return;

            try
            {
                BeginInvoke(() =>
                {
                    if (IsDisposed)
                        return;
                    BindSelection();
                    _tracks.Invalidate();
                    PublishNow();
                });
            }
            catch (InvalidOperationException)
            {
                // La ventana puede cerrarse mientras termina la reparación.
            }
        });
    }

    void RefreshCreditsFromDatabase()
    {
        try
        {
            var persistedCredits = _database.LoadSettings().Credits;
            _credits = persistedCredits;
            _settings = _settings with { Credits = persistedCredits };
            RefreshCreditDisplays();
        }
        catch (Exception ex)
        {
            WriteErrorLog($"NO SE PUDO ACTUALIZAR EL SALDO DESDE SQLITE; error={ex.GetType().Name}: {ex.Message}");
        }
    }

    void RefreshCreditDisplays()
    {
        var availableCredits = AvailableCredits;
        _matrix.Credits = availableCredits;
        _albumCarousel.Credits = availableCredits;
        _matrix.Invalidate();
        _albumCarousel.Invalidate();
        PublishNow();
        _now.Invalidate();
        Invalidate(new Rectangle(0, 0, ClientSize.Width, _headerH + 4));
    }

    int AvailableCredits => Math.Max(0, _credits - ReservedCredits);

    bool IsFreePlayback => _randomItem?.Origin == PlaybackOrigin.Free;

    QueueItem? CurrentItem => _currentPriority ??
        (_queuePos >= 0 && _queuePos < _queue.Count ? _queue[_queuePos] : null);

    QueueItem? NextItem => _priorityQueue.Count > 0
        ? _priorityQueue[0]
        : (_queuePos + 1 >= 0 && _queuePos + 1 < _queue.Count ? _queue[_queuePos + 1] : null);

    void ShowTransientPopup(string message)
    {
        if (IsDisposed || !IsHandleCreated)
            return;

        if (_noticePopup is { IsDisposed: false })
            _noticePopup.Close();

        var popup = new Form
        {
            FormBorderStyle = FormBorderStyle.None,
            StartPosition = FormStartPosition.CenterParent,
            ShowInTaskbar = false,
            ShowIcon = false,
            TopMost = true,
            BackColor = Palette.Bg,
            ClientSize = new Size(700, 124),
            Padding = new Padding(10)
        };

        var neonPanel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Palette.Panel,
            Padding = new Padding(18, 8, 18, 10)
        };
        neonPanel.Paint += (_, e) =>
        {
            Palette.Prepare(e.Graphics);
            var bounds = new RectangleF(2, 2, neonPanel.ClientSize.Width - 5, neonPanel.ClientSize.Height - 5);
            Palette.GlowRound(e.Graphics, bounds, 14, Palette.Cyan, 0.85f, true);
            Palette.Corners(e.Graphics, bounds, Palette.Magenta, 13);
        };

        var brand = new Label
        {
            Dock = DockStyle.Top,
            Height = 30,
            Text = "ROCKOLA NEON",
            TextAlign = ContentAlignment.MiddleCenter,
            ForeColor = Palette.Cyan,
            BackColor = Palette.Panel,
            Font = Palette.FontOf("Bahnschrift", 14, FontStyle.Bold)
        };
        var notice = new Label
        {
            Dock = DockStyle.Fill,
            Text = message,
            TextAlign = ContentAlignment.MiddleCenter,
            ForeColor = Palette.Ink,
            BackColor = Palette.Panel,
            Font = Palette.FontOf("Bahnschrift", 15, FontStyle.Bold)
        };
        neonPanel.Controls.Add(notice);
        neonPanel.Controls.Add(brand);
        popup.Controls.Add(neonPanel);
        _noticePopup = popup;

        var timer = new System.Windows.Forms.Timer { Interval = 1500 };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            if (!popup.IsDisposed)
                popup.Close();
        };
        popup.FormClosed += (_, _) =>
        {
            timer.Stop();
            timer.Dispose();
            if (ReferenceEquals(_noticePopup, popup))
                _noticePopup = null;
        };

        popup.Show(this);
        timer.Start();
    }

    void StartQueue()
{
        _licenseStatus = LicenseRuntimeService.GetSnapshot(forceRefresh: true);
        _lastLicenseRefreshUtc = DateTime.UtcNow;
        if (!_licenseStatus.AllowsPlayback)
        {
            _error = _licenseStatus.Message;
            PublishNow();
            return;
        }

        var current = CurrentItem;
        if (current == null)
            return;

        if (current.Track.IsVideo)
        {
            HideDigitalSignageOutput();
            if (!TryShowVideoOutput())
            {
                const string warning = "VIDEO / KARAOKE REQUIERE UN SEGUNDO MONITOR CONECTADO";

                // Una pista no cobrada que perdió su pantalla se rechaza:
                // nunca debe quedarse como CurrentItem bloqueando el audio.
                if (current.Charged)
                {
                    _error = "RECUPERACIÓN PENDIENTE: CONECTA EL SEGUNDO MONITOR PARA REANUDAR EL VIDEO";
                    PublishNow();
                    return;
                }

                _error = warning;
                WriteErrorLog($"VIDEO_RECHAZADO; motivo=PANTALLA_SECUNDARIA_AUSENTE; pista=\"{current.Track.Title}\";");
                if (_currentPriority != null)
                    _currentPriority = null;
                else if (_queuePos >= 0 && _queuePos < _queue.Count)
                    _queue.RemoveAt(_queuePos);
                else
                {
                    PublishNow();
                    return;
                }

                // Las solicitudes VIP conservan su prioridad; si no hay VIP,
                // continúa la siguiente pista normal en su posición actual.
                if (_priorityQueue.Count > 0)
                {
                    _currentPriority = _priorityQueue[0];
                    _priorityQueue.RemoveAt(0);
                }
                else if (_queuePos < 0 || _queuePos >= _queue.Count)
                {
                    _queue.Clear();
                    _priorityQueue.Clear();
                    _currentPriority = null;
                    _queuePos = -1;
                    _database.ClearPlaybackSession();
                    _tracks.NowPlaying = null;
                    _tracks.Invalidate();
                    PublishNow();
                    return;
                }

                StartQueue();
                _error = warning;
                PublishNow();
                return;
            }
        }
        else
        {
            HideVideoOutput();
        }

        _startingQueueItem = current;
        // Guardar antes de iniciar: si el equipo cae durante el arranque,
        // la pista queda pendiente y se cobrará al comenzar en la recuperación.
        SavePlaybackSession();
        // Detener cualquier video promocional ANTES de abrir el motor musical.
        // Las imágenes permanecen visibles durante audio; los videos musicales ocultan toda la señalización.
        RefreshDigitalSignageOutput(force: true);
        _error = _audio.Play(current.Track);
        if (_error != null)
        {
            _startingQueueItem = null;
            WriteErrorLog($"FALLO_INICIO_PAGADO; {DescribeQueueItem(current)}; error={_error}");
            if (current.Track.IsVideo)
                HideVideoOutput();
        }
        if (!current.Track.IsVideo || _error != null)
            RefreshDigitalSignageOutput(force: true);

        _tracks.NowPlaying = PlayingTrackIfVisible();
        _tracks.Invalidate();
        PublishNow();
    }


    static bool HasSecondaryScreen() =>
        Screen.AllScreens.Any(screen => !screen.Primary);

    bool TryShowVideoOutput()
    {
        var secondary = Screen.AllScreens.FirstOrDefault(screen => !screen.Primary);
        if (secondary == null)
            return false;

        if (_videoOutput == null || _videoOutput.IsDisposed)
            _videoOutput = new VideoOutputForm(_audio.MediaPlayer);

        _videoOutput.ShowOnScreen(secondary, this);
        return true;
    }

    void HideVideoOutput()
    {
        if (_videoOutput == null)
            return;

        _videoOutput.DetachMediaPlayer();
        if (!_videoOutput.IsDisposed)
        {
            _videoOutput.Close();
            _videoOutput.Dispose();
        }
        _videoOutput = null;
    }

    void HideDigitalSignageOutput()
    {
        _digitalSignageOutput?.PauseOutput();
    }

    void RefreshDigitalSignageOutput(bool force = false)
    {
        // Recargar la preferencia guardada sin hacer I/O en cada frame.
        // El checkbox gobierna el módulo completo incluso si se cambia con la app abierta.
        if (force || (DateTime.UtcNow - _lastSignageSettingsReload).TotalSeconds >= 1)
        {
            _digitalSignageSettings = DigitalSignageService.LoadSettings();
            _lastSignageSettingsReload = DateTime.UtcNow;
        }

        if (!_digitalSignageSettings.Enabled)
        {
            // Desactivado = módulo inexistente en ejecución: detener audio promocional,
            // liberar imagen, timer y ventana; RockolaNeon sigue operando normalmente.
            if (_digitalSignageOutput != null)
            {
                _digitalSignageOutput.StopOutput();
                _digitalSignageOutput.Dispose();
                _digitalSignageOutput = null;
            }
            return;
        }

        var secondary = Screen.AllScreens.FirstOrDefault(screen => !screen.Primary);
        var active = CurrentItem ?? (IsFreePlayback ? _randomItem : null);
        var videoActive = (_videoOutput is { Visible: true } && !_audio.IsPromotionalVideo) ||
            (active?.Track.IsVideo == true && (_audio.IsPlaying || _audio.IsPaused));

        if (secondary == null || videoActive)
        {
            HideDigitalSignageOutput();
            return;
        }

        if (_digitalSignageOutput == null || _digitalSignageOutput.IsDisposed)
            _digitalSignageOutput = new DigitalSignageOutputForm(_digitalSignageSettings,
                PlayPromotionalVideo, StopPromotionalVideo);

        // Los videos promocionales solo se permiten en reposo real: sin pista actual,
        // sin reproducción gratuita y sin audio reproduciéndose o pausado.
        // Esta llamada se ejecuta en cada refresco y corta el MP4 antes de iniciar música.
        var allowPromotionalVideos = _licenseStatus.AllowsPlayback && active == null &&
            (!_audio.IsPlaying || _audio.IsPromotionalVideo) && !_audio.IsPaused;
        _digitalSignageOutput.SetVideoAllowed(allowPromotionalVideos);

        if (force || (DateTime.UtcNow - _lastSignageRefresh).TotalSeconds >= 1)
        {
            _lastSignageRefresh = DateTime.UtcNow;
            _digitalSignageOutput.ShowOnScreen(secondary, this, _digitalSignageSettings,
                allowPromotionalVideos);
        }
    }

    void PlayPromotionalVideo(string filePath)
    {
        _licenseStatus = LicenseRuntimeService.GetSnapshot(forceRefresh: true);
        _lastLicenseRefreshUtc = DateTime.UtcNow;
        // La publicidad comparte exactamente el mismo MediaPlayer que los videos musicales.
        // Nunca se inicia si existe una pista pagada, gratuita o pausada.
        if (IsDisposed || !_licenseStatus.AllowsPlayback || CurrentItem != null || IsFreePlayback ||
            (_audio.IsPlaying && !_audio.IsPromotionalVideo) || _audio.IsPaused)
        {
            _digitalSignageOutput?.PromotionalVideoFailed();
            return;
        }

        if (!TryShowVideoOutput())
        {
            _digitalSignageOutput?.PromotionalVideoFailed();
            return;
        }

        var error = _audio.PlayPromotionalVideo(filePath);
        if (error != null)
        {
            WriteErrorLog($"FALLO_VIDEO_PROMOCIONAL; archivo=\"{filePath}\"; error={error}");
            HideVideoOutput();
            _digitalSignageOutput?.PromotionalVideoFailed();
        }
    }

    void StopPromotionalVideo()
    {
        _audio.StopPromotionalVideo();
        if (_audio.IsPromotionalVideo || _videoOutput is { Visible: true })
            HideVideoOutput();
    }

    void OnPromotionalVideoFinished()
    {
        if (IsDisposed)
            return;
        try
        {
            BeginInvoke(() =>
            {
                if (IsDisposed || !_audio.IsPromotionalVideo)
                    return;
                _audio.StopPromotionalVideo();
                HideVideoOutput();
                _digitalSignageOutput?.PromotionalVideoFinished();
                RefreshDigitalSignageOutput(force: true);
            });
        }
        catch (InvalidOperationException) { }
    }

    void OnAudioStarted()
    {
        var item = _startingQueueItem;
        if (item == null || item.Charged || IsDisposed)
            return;

        try
        {
            BeginInvoke(() => RegisterStartedQueueItem(item));
        }
        catch (InvalidOperationException)
        {
            // La ventana puede estar cerrándose.
        }
    }

    void RegisterStartedQueueItem(QueueItem item)
    {
        if (IsDisposed)
            return;

        _licenseStatus = LicenseRuntimeService.GetSnapshot(forceRefresh: true);
        _lastLicenseRefreshUtc = DateTime.UtcNow;
        if (!_licenseStatus.AllowsPlayback)
        {
            _audio.Stop();
            _startingQueueItem = null;
            if (CurrentItem != null)
                SavePlaybackSession();
            HideVideoOutput();
            RefreshDigitalSignageOutput(force: true);
            _error = _licenseStatus.Message;
            PublishNow();
            return;
        }

        if (item.Charged ||
            !ReferenceEquals(CurrentItem, item) ||
            !ReferenceEquals(_startingQueueItem, item))
            return;

        if (_credits < item.Cost)
        {
            WriteCreditLog($"DEBITO_RECHAZADO; origen={(item.IsPriority ? "VIP" : "NORMAL")}; pista=\"{item.Track.Title}\"; requeridos={item.Cost}; disponibles={_credits};");
            _audio.Stop();
            _startingQueueItem = null;
            if (item.Track.IsVideo)
            {
                HideVideoOutput();
                RefreshDigitalSignageOutput(force: true);
            }
            _error = $"CRÉDITOS INSUFICIENTES AL INICIAR · SE REQUIEREN {item.Cost}";
            PublishNow();
            return;
        }

        WritePlaybackLog($"INICIO; origen={(item.IsPriority ? "VIP" : "NORMAL")}; {DescribeQueueItem(item)}; saldo_antes={_credits};");
        try
        {
            var previousBalance = _credits;
            var newBalance = _credits - item.Cost;
            item.Charged = true;
            _database.RegisterConsumptionAndSavePlayback(newBalance, item.Category, item.Cost,
                _settings.PricePerCredit, _settings.BarOwnerPercent,
                $"{item.Album.Artist} · {item.Album.Title} · {item.Track.Title}",
                SerializePlaybackSession());
            _credits = newBalance;
            _settings = _settings with { Credits = _credits };
            WriteCreditLog($"DEBITO_REALIZADO; origen={(item.IsPriority ? "VIP" : "NORMAL")}; pista=\"{item.Track.Title}\"; costo={item.Cost}; saldo_anterior={previousBalance}; saldo_nuevo={newBalance};");
            _startingQueueItem = null;
            _error = null;
        }
        catch (Exception ex)
        {
            WriteErrorLog($"FALLO_REGISTRO_CONSUMO; {DescribeQueueItem(item)}; error={ex.GetType().Name}: {ex.Message}");
            item.Charged = false;
            _audio.Stop();
            _startingQueueItem = null;
            if (item.Track.IsVideo)
            {
                HideVideoOutput();
                RefreshDigitalSignageOutput(force: true);
            }
            _error = $"NO SE PUDO REGISTRAR EL CONSUMO · {ex.Message}";
        }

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
            var isFree = IsFreePlayback;
            var finishedItem = isFree ? _randomItem : CurrentItem;
            BeginInvoke(() =>
            {
                if (finishedItem != null)
                {
                    var origin = isFree ? "FREE" : finishedItem.IsPriority ? "VIP" : "NORMAL";
                    WritePlaybackLog($"FIN; origen={origin}; {DescribeQueueItem(finishedItem)}; cola_vip={_priorityQueue.Count}; cola_normal={_queue.Count};");
                }
                if (isFree)
                    FinishRandomPlayback();
                else
                    AdvanceQueue();
            });
        }
        catch (InvalidOperationException)
        {
            // The form is closing.
        }
    }

    void AdvanceQueue()
    {
        if (_currentPriority != null)
        {
            _currentPriority = null;
            if (_priorityQueue.Count > 0)
            {
                _currentPriority = _priorityQueue[0];
                _priorityQueue.RemoveAt(0);
                StartQueue();
                return;
            }
            _queuePos++;
        }
        else if (_priorityQueue.Count > 0)
        {
            _currentPriority = _priorityQueue[0];
            _priorityQueue.RemoveAt(0);
            StartQueue();
            return;
        }
        else
        {
            _queuePos++;
        }

        if (_queuePos >= 0 && _queuePos < _queue.Count)
        {
            StartQueue();
            return;
        }

        _queue.Clear();
        _priorityQueue.Clear();
        _currentPriority = null;
        _queuePos = -1;
        _database.ClearPlaybackSession();
        _audio.Stop();
        HideVideoOutput();
        RefreshDigitalSignageOutput(force: true);
        _tracks.NowPlaying = null;
        _tracks.Invalidate();
        _lastUserActivity = DateTime.UtcNow;
        PublishNow();
    }


    PersistedQueueItem ToPersistedItem(QueueItem item) => new(
        item.Album.Title, item.Album.Artist, item.Track.Title, item.Track.Artist,
        item.Track.FilePath, item.Track.IsVideo, item.Cost, item.Category,
        item.IsPriority, item.Charged);

    string SerializePlaybackSession()
    {
        var current = CurrentItem;
        if (current == null)
            return "";
        var normalStart = _currentPriority != null
            ? Math.Max(0, _queuePos)
            : Math.Max(0, _queuePos + 1);
        var normalPending = _queue.Skip(normalStart).Select(ToPersistedItem).ToList();
        var priorityPending = _priorityQueue.Select(ToPersistedItem).ToList();
        return JsonSerializer.Serialize(new PersistedPlaybackSession(
            ToPersistedItem(current), normalPending, priorityPending));
    }

    void SavePlaybackSession()
    {
        if (IsFreePlayback)
            return;
        var json = SerializePlaybackSession();
        if (string.IsNullOrEmpty(json))
            _database.ClearPlaybackSession();
        else
            _database.SavePlaybackSession(json);
    }

    QueueItem? RestoreQueueItem(PersistedQueueItem saved)
    {
        var album = _library.Albums.FirstOrDefault(a =>
            string.Equals(a.Title, saved.AlbumTitle, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(a.Artist, saved.AlbumArtist, StringComparison.OrdinalIgnoreCase));
        if (album == null)
            return null;

        var track = album.Tracks.FirstOrDefault(t =>
            (!string.IsNullOrWhiteSpace(saved.FilePath) &&
             string.Equals(t.FilePath, saved.FilePath, StringComparison.OrdinalIgnoreCase)) ||
            (string.IsNullOrWhiteSpace(saved.FilePath) &&
             string.Equals(t.Title, saved.TrackTitle, StringComparison.OrdinalIgnoreCase) &&
             string.Equals(t.Artist, saved.TrackArtist, StringComparison.OrdinalIgnoreCase)));
        if (track == null || track.IsVideo != saved.IsVideo ||
            (!track.IsDemo && (string.IsNullOrWhiteSpace(track.FilePath) || !File.Exists(track.FilePath))))
            return null;

        return new QueueItem
        {
            Album = album, Track = track, Cost = saved.Cost, Category = saved.Category,
            IsPriority = saved.IsPriority, Charged = saved.Charged
        };
    }

    void RestorePlaybackSession()
    {
        var json = _database.LoadPlaybackSession();
        if (string.IsNullOrWhiteSpace(json))
            return;

        try
        {
            var saved = JsonSerializer.Deserialize<PersistedPlaybackSession>(json);
            if (saved == null)
                return;

            var current = RestoreQueueItem(saved.Current);
            if (current == null)
            {
                _database.ClearPlaybackSession();
                _error = "NO SE PUDO RECUPERAR LA CANCIÓN: EL ARCHIVO YA NO ESTÁ DISPONIBLE";
                PublishNow();
                return;
            }

            _queue.Clear();
            _priorityQueue.Clear();
            _currentPriority = null;

            if (current.IsPriority)
            {
                _currentPriority = current;
                _queue.AddRange(saved.NormalPending.Select(RestoreQueueItem).OfType<QueueItem>());
                _priorityQueue.AddRange(saved.PriorityPending.Select(RestoreQueueItem).OfType<QueueItem>());
            }
            else
            {
                _queue.Add(current);
                _queue.AddRange(saved.NormalPending.Select(RestoreQueueItem).OfType<QueueItem>());
                _priorityQueue.AddRange(saved.PriorityPending.Select(RestoreQueueItem).OfType<QueueItem>());
            }

            _queuePos = _currentPriority == null ? 0 : 0;
            // AudioEngine.Play siempre comienza desde cero: el cliente escucha la pista completa.
            // Charged se conserva para impedir un segundo débito de la misma reproducción.
            // StartQueue valida la pantalla y descarta videos no cobrados que no puedan salir,
            // sin dejar bloqueada la cola normal. Los ya cobrados quedan pendientes de monitor.
            if (!current.Track.IsVideo)
                HideVideoOutput();

            _lastUserActivity = DateTime.UtcNow;
            StartQueue();
        }
        catch (Exception ex)
        {
            _database.ClearPlaybackSession();
            _error = $"NO SE PUDO RECUPERAR LA COLA · {ex.Message}";
            PublishNow();
        }
    }

    static string DescribeQueueItem(QueueItem item) =>
        $"artista=\"{item.Album.Artist}\"; album=\"{item.Album.Title}\"; pista=\"{item.Track.Title}\"; medio={(item.Track.IsVideo ? "VIDEO" : "AUDIO")}; costo={item.Cost}; categoria={item.Category}; cobrada={item.Charged}";

    void WriteTroubleshootingLog(string fileName, string category, bool enabled, string message)
    {
        if (!enabled)
            return;
        try
        {
            var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RockolaNeon");
            Directory.CreateDirectory(folder);
            lock (TroubleshootingLogSync)
                File.AppendAllText(Path.Combine(folder, fileName),
                    $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] [{category}] {message}{Environment.NewLine}");
        }
        catch (Exception ex)
        {
            System.Diagnostics.Trace.WriteLine($"ROCKOLANEON_LOG_ERROR; archivo={fileName}; {ex.GetType().Name}: {ex.Message}");
        }
    }

    void WritePlaybackLog(string message) =>
        WriteTroubleshootingLog("playback.log", "PLAYBACK", _settings.LogPlaybackEvents, message);

    void WriteQueueLog(string message) =>
        WriteTroubleshootingLog("queue.log", "QUEUE", _settings.LogQueueEvents, message);

    void WriteCreditLog(string message) =>
        WriteTroubleshootingLog("credits.log", "CREDITS", _settings.LogCreditEvents, message);

    void WriteErrorLog(string message) =>
        WriteTroubleshootingLog("errors.log", "ERROR", _settings.LogErrorEvents, message);

    void WriteIdlePlaybackDiagnostic(string message) =>
        WriteTroubleshootingLog("idle-playback.log", "IDLE", _settings.LogIdleEvents, message);

    void TryStartIdlePlayback()
    {
        if (!_licenseStatus.AllowsPlayback)
            return;

        var now = DateTime.UtcNow;
        if ((now - _lastUserActivity).TotalMinutes < _settings.IdleRandomMinutes)
            return;

        // Mantener el comportamiento: la actividad, las colas y el buscador
        // bloquean la música gratuita; solo se registra por qué no puede arrancar.
        var blockers = new List<string>();
        if (_overlay) blockers.Add("BUSCADOR_ABIERTO");
        if (IsFreePlayback) blockers.Add("YA_HAY_REPRODUCCION_GRATUITA");
        if (CurrentItem != null) blockers.Add("HAY_PISTA_ACTUAL");
        if (_audio.IsPlaying) blockers.Add("REPRODUCTOR_ACTIVO");
        if (_audio.IsPaused) blockers.Add("REPRODUCTOR_PAUSADO");
        if (_queue.Count > 0) blockers.Add($"COLA_NORMAL:{_queue.Count}");
        if (_priorityQueue.Count > 0) blockers.Add($"COLA_VIP:{_priorityQueue.Count}");

        if (blockers.Count > 0)
        {
            if ((now - _lastIdleDiagnostic).TotalSeconds >= 10)
            {
                _lastIdleDiagnostic = now;
                WriteIdlePlaybackDiagnostic(
                    $"NO_INICIA; reposo={_settings.IdleRandomMinutes}min; bloqueos={string.Join(",", blockers)}");
            }
            return;
        }

        // Evita recorrer el catálogo 30 veces por segundo si no hay archivos válidos,
        // pero conserva el tiempo de inactividad para reintentar sin exigir otra espera completa.
        if ((now - _lastIdleRandomAttempt).TotalSeconds < 10)
            return;
        _lastIdleRandomAttempt = now;

        var allItems = _library.Albums
            .SelectMany(album => album.Tracks.Select(track => new QueueItem { Album = album, Track = track }))
            .ToList();
        var hasSecondaryScreen = HasSecondaryScreen();
        var demoCount = allItems.Count(item => item.Track.IsDemo);
        var existingFileCount = allItems.Count(item =>
            !item.Track.IsDemo &&
            !string.IsNullOrWhiteSpace(item.Track.FilePath) &&
            File.Exists(item.Track.FilePath));
        var missingFileCount = allItems.Count(item =>
            !item.Track.IsDemo &&
            (string.IsNullOrWhiteSpace(item.Track.FilePath) || !File.Exists(item.Track.FilePath)));
        var videosWithoutScreen = allItems.Count(item => item.Track.IsVideo && !hasSecondaryScreen);

        var candidates = allItems
            .Where(item => (item.Track.IsDemo ||
                    (!string.IsNullOrWhiteSpace(item.Track.FilePath) && File.Exists(item.Track.FilePath))) &&
                (!item.Track.IsVideo || hasSecondaryScreen))
            .ToList();

        if (candidates.Count == 0)
        {
            WriteIdlePlaybackDiagnostic(
                $"SIN_CANDIDATOS; reposo={_settings.IdleRandomMinutes}min; total={allItems.Count}; " +
                $"demo={demoCount}; archivos_existentes={existingFileCount}; archivos_faltantes={missingFileCount}; " +
                $"videos_sin_pantalla={videosWithoutScreen}; pantalla_secundaria={hasSecondaryScreen}");
            return;
        }

        var selected = candidates[Random.Shared.Next(candidates.Count)];
        WriteIdlePlaybackDiagnostic(
            $"INTENTO_REPRODUCCION; candidatos={candidates.Count}; tipo={(selected.Track.IsVideo ? "VIDEO" : "AUDIO")}; " +
            $"artista=\"{selected.Album.Artist}\"; album=\"{selected.Album.Title}\"; pista=\"{selected.Track.Title}\"; " +
            $"pantalla_secundaria={hasSecondaryScreen}");

        if (selected.Track.IsVideo)
        {
            HideDigitalSignageOutput();
            if (!TryShowVideoOutput())
            {
                WriteIdlePlaybackDiagnostic("FALLO_PANTALLA; no se pudo abrir la salida de video.");
                WriteErrorLog("FALLO_PANTALLA_GRATUITA; no se pudo abrir la salida de video.");
                _lastUserActivity = DateTime.UtcNow;
                return;
            }
        }
        else
        {
            HideVideoOutput();
        }

        selected.Origin = PlaybackOrigin.Free;
        _licenseStatus = LicenseRuntimeService.GetSnapshot(forceRefresh: true);
        _lastLicenseRefreshUtc = DateTime.UtcNow;
        if (!_licenseStatus.AllowsPlayback)
        {
            _error = _licenseStatus.Message;
            PublishNow();
            return;
        }

        _randomItem = selected;
        _startingQueueItem = null;
        // Si es audio gratuito, se conservan las imágenes pero se detiene antes cualquier MP4.
        // Si es video musical/karaoke, la rutina oculta toda la señalización.
        RefreshDigitalSignageOutput(force: true);
        _error = _audio.Play(selected.Track);
        if (_error != null)
        {
            WriteIdlePlaybackDiagnostic($"FALLO_AUDIO; {_error}");
            WriteErrorLog($"FALLO_AUDIO_GRATUITO; pista=\"{selected.Track.Title}\"; error={_error}");
            _randomItem = null;
            HideVideoOutput();
            RefreshDigitalSignageOutput(force: true);
            _lastUserActivity = DateTime.UtcNow;
            PublishNow();
            return;
        }

        if (!selected.Track.IsVideo)
            RefreshDigitalSignageOutput(force: true);

        try
        {
            _database.RecordRandomPlayback(selected.Track.IsVideo,
                $"{selected.Album.Artist} · {selected.Album.Title} · {selected.Track.Title}");
        }
        catch (Exception ex)
        {
            WriteIdlePlaybackDiagnostic($"FALLO_REGISTRO; {ex.GetType().Name}: {ex.Message}");
            WriteErrorLog($"FALLO_REGISTRO_GRATUITO; {ex.GetType().Name}: {ex.Message}");
            _audio.Stop();
            _randomItem = null;
            HideVideoOutput();
            _error = $"NO SE PUDO REGISTRAR LA REPRODUCCIÓN ALEATORIA · {ex.Message}";
            _lastUserActivity = DateTime.UtcNow;
            PublishNow();
            return;
        }

        WriteIdlePlaybackDiagnostic($"REPRODUCCION_GRATUITA_INICIADA; artista=\"{selected.Album.Artist}\"; album=\"{selected.Album.Title}\"; pista=\"{selected.Track.Title}\"; medio={(selected.Track.IsVideo ? "VIDEO" : "AUDIO")};");
        WritePlaybackLog($"INICIO; origen=FREE; {DescribeQueueItem(selected)}; saldo={_credits};");
        _error = null;
        PublishNow();
    }

    void FinishRandomPlayback()
    {
        if (!IsFreePlayback)
            return;
        _randomItem = null;
        _lastUserActivity = DateTime.UtcNow;
        WriteQueueLog($"FIN_FREE_Y_COLA; siguiente={( _priorityQueue.Count > 0 ? "VIP" : _queue.Count > 0 ? "NORMAL" : "NINGUNA")}; cola_vip={_priorityQueue.Count}; cola_normal={_queue.Count};");

        // Las solicitudes hechas durante la reproducción ambiental esperan
        // hasta que termine; primero se atiende la cola VIP y luego la normal.
        if (_priorityQueue.Count > 0)
        {
            _currentPriority = _priorityQueue[0];
            _priorityQueue.RemoveAt(0);
            StartQueue();
            return;
        }

        if (_queue.Count > 0)
        {
            _queuePos = 0;
            StartQueue();
            return;
        }

        HideVideoOutput();
        RefreshDigitalSignageOutput(force: true);
        _tracks.NowPlaying = PlayingTrackIfVisible();
        _tracks.Invalidate();
        PublishNow();
    }

    bool IsQueued(Track track)
    {
        if (_priorityQueue.Any(item => ReferenceEquals(item.Track, track)))
            return true;
        for (var i = _queuePos + 1; i < _queue.Count; i++)
        {
            if (ReferenceEquals(_queue[i].Track, track))
                return true;
        }
        return false;
    }

    Track? PlayingTrackIfVisible()
    {
        var item = CurrentItem;
        return item != null && SelectedAlbum?.Id == item.Album.Id ? item.Track : null;
    }

    void UpdatePlaybackPanelRotation()
    {
        var current = CurrentItem ?? (IsFreePlayback ? _randomItem : null);
        var next = NextItem;
        var now = DateTime.UtcNow;

        // Una nueva pista actual o un nuevo siguiente elemento reinicia el ciclo
        // mostrando primero la reproducción vigente durante diez segundos.
        if (!ReferenceEquals(current, _playbackPanelCurrentItem) ||
            !ReferenceEquals(next, _playbackPanelNextItem))
        {
            _playbackPanelCurrentItem = current;
            _playbackPanelNextItem = next;
            _showNextPlaybackPanel = false;
            _playbackPanelSwitchAt = now.AddSeconds(10);
            return;
        }

        if (next == null)
        {
            _showNextPlaybackPanel = false;
            _playbackPanelSwitchAt = now.AddSeconds(10);
            return;
        }

        if (now < _playbackPanelSwitchAt)
            return;

        _showNextPlaybackPanel = !_showNextPlaybackPanel;
        _playbackPanelSwitchAt = now.AddSeconds(_showNextPlaybackPanel ? 3 : 10);
    }

    void PublishNow(float? glow = null)
    {
        QueueItem? current = CurrentItem ?? (IsFreePlayback ? _randomItem : null);
        QueueItem? next = NextItem;
        var duration = current?.Track.Duration ?? TimeSpan.Zero;
        if (_audio.Length > TimeSpan.Zero)
            duration = _audio.Length;

        _now.State = new PlaybackView
        {
            Title = current?.Track.Title ?? "Silencio",
            Artist = current?.Track.Artist ?? "Elige un álbum, entra a las pistas y pulsa Enter",
            Cover = current?.Album.Cover,
            Position = current == null ? TimeSpan.Zero : _audio.Position,
            Duration = duration,
            Active = current != null && (_audio.IsPlaying || _audio.IsPaused),
            Paused = _audio.IsPaused,
            Next = next?.Track.Title ?? "",
            NextArtist = next?.Track.Artist ?? "",
            ShowNext = _showNextPlaybackPanel && next != null,
            QueueLeft = _priorityQueue.Count + Math.Max(0, _queue.Count - _queuePos - 1),
            Demo = current?.Track.IsDemo == true,
            IsVideo = current?.Track.IsVideo == true,
            Status = _error ?? "",
            Phase = _phase,
            Glow = glow ?? (0.5f + 0.5f * MathF.Sin(_phase)),
            Credits = AvailableCredits
        };
        _now.Invalidate();
    }

    static void DrawNeonText(Graphics graphics, string text, Font font, Color color, RectangleF bounds)
    {
        using var format = new StringFormat
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center,
            Trimming = StringTrimming.EllipsisCharacter,
            FormatFlags = StringFormatFlags.NoWrap
        };
        using (var glow = new SolidBrush(Color.FromArgb(72, color)))
        {
            foreach (var (x, y) in new[] { (-1.4f, 0f), (1.4f, 0f), (0f, -1.4f), (0f, 1.4f) })
                graphics.DrawString(text, font, glow, new RectangleF(bounds.X + x, bounds.Y + y, bounds.Width, bounds.Height), format);
        }
        using var core = new SolidBrush(color);
        graphics.DrawString(text, font, core, bounds, format);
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
