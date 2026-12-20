using RockolaNeon.Models;
using RockolaNeon.Services;
using RockolaNeon.Ui;

namespace RockolaNeon;

sealed class MaintenanceForm : Form
{
    readonly TextBox _company = new();
    readonly TextBox _venue = new();
    readonly NumericUpDown _normalAudioCost = new();
    readonly NumericUpDown _normalVideoCost = new();
    readonly NumericUpDown _vipAudioCost = new();
    readonly NumericUpDown _vipVideoCost = new();
    readonly TextBox _musicFolder = new();
    readonly Label _scanSummary = new();
    readonly Label _creditsBalanceLabel = new();
    readonly ProgressBar _scanProgress = new();
    Button _processMusicButton = null!;
    Button _clearCatalogButton = null!;
    readonly NumericUpDown _pricePerCredit = new();
    readonly NumericUpDown _barOwnerPercent = new();
    readonly NumericUpDown _idleRandomMinutes = new();
    readonly NumericUpDown _idleAlbumShuffleSeconds = new();
    readonly DateTimePicker _reportFrom = new();
    readonly DateTimePicker _reportTo = new();
    readonly Panel _reportPanel = new();
    readonly RockolaDatabase _database;
    sealed class AccentFramePanel : Panel
    {
        Color _accent = Palette.Cyan;

        public AccentFramePanel()
        {
            BackColor = Color.Black;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        public void SetAccent(Color accent)
        {
            if (_accent == accent) return;
            _accent = accent;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.None;
            using var pen = new Pen(_accent, 3f);
            e.Graphics.DrawRectangle(pen, 1, 1, ClientSize.Width - 3, ClientSize.Height - 3);
        }
    }

    readonly AccentFramePanel _tabFrame = new();
    readonly TabControl _tabs = new();
    readonly TabPage _configurationTab = new() { Text = "CONFIGURACIÓN" };
    readonly TabPage _dashboardTab = new() { Text = "DASHBOARD" };
    readonly TabPage _soundIntelligenceTab = new() { Text = "SOUND INTELLIGENCE" };
    readonly TabPage _digitalSignageTab = new() { Text = "SEÑALIZACIÓN DIGITAL" };
    readonly TabPage _troubleshootingTab = new() { Text = "TROUBLESHOOTING" };
    readonly TabPage _licensingTab = new() { Text = "LICENCIAMIENTO" };
    readonly Label _licenseStatusLabel = new();
    readonly CheckBox _logPlayback = new();
    readonly CheckBox _logQueues = new();
    readonly CheckBox _logCredits = new();
    readonly CheckBox _logIdle = new();
    readonly CheckBox _logErrors = new();
    readonly Button _saveButton = new();
    readonly Button _cancelButton = new();
    TabPage _activeTab = null!;

    public RockolaSettings Settings { get; private set; }
    public LibraryLoad? ImportedLibrary { get; private set; }
    public bool CatalogWasCleared { get; private set; }
    public event EventHandler? CatalogCleared;
    public event EventHandler? CreditsReset;

    public MaintenanceForm(RockolaSettings settings, RockolaDatabase database)
    {
        Settings = settings;
        _database = database;
        var databasePath = database.DatabasePath;
        Text = "MANTENIMIENTO · ROCKOLA NEON";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false;
        ClientSize = new Size(1240, 960);
        BackColor = Color.Black; ForeColor = Palette.Ink; Font = Palette.Body; KeyPreview = true;

        _tabFrame.Bounds = new Rectangle(24, 82, 1192, 774);
        _tabs.Bounds = new Rectangle(4, 4, 1184, 766);
        _tabs.Font = Palette.BodyBold;
        _tabs.SizeMode = TabSizeMode.Fixed;
        _tabs.ItemSize = new Size(190, 50);
        _tabs.DrawMode = TabDrawMode.OwnerDrawFixed;
        _tabs.Padding = new Point(12, 8);
        _tabs.BackColor = Color.Black;
        _tabs.ForeColor = Palette.Cyan;
        _tabs.TabPages.Add(_configurationTab);
        _tabs.TabPages.Add(_dashboardTab);
        _tabs.TabPages.Add(_soundIntelligenceTab);
        _tabs.TabPages.Add(_digitalSignageTab);
        _tabs.TabPages.Add(_troubleshootingTab);
        _tabs.TabPages.Add(_licensingTab);
        _tabs.DrawItem += DrawMaintenanceTab;
        _tabs.SelectedIndexChanged += (_, _) =>
        {
            _tabFrame.SetAccent(_tabs.SelectedIndex switch
            {
                0 => Palette.Cyan,
                1 => Palette.Magenta,
                2 => Palette.Purple,
                3 => Palette.Green,
                4 => Palette.Purple,
                _ => Palette.Cyan
            });
            FocusFirstOnSelectedTab();
        };
        _configurationTab.AutoScroll = true;
        _dashboardTab.AutoScroll = true;
        _tabFrame.Controls.Add(_tabs);
        Controls.Add(_tabFrame);
        _configurationTab.BackColor = Color.Black;
        _dashboardTab.BackColor = Color.Black;
        _soundIntelligenceTab.BackColor = Color.Black;
        _digitalSignageTab.BackColor = Color.Black;
        _activeTab = _configurationTab;

        Controls.Add(new Label { Text = "ROCKOLANEON  /  CENTRO DE CONTROL", Font = Palette.FontOf("Bahnschrift", 22, FontStyle.Bold),
            ForeColor = Palette.Cyan, AutoSize = false, TextAlign = ContentAlignment.MiddleLeft,
            BackColor = Color.Black, Bounds = new Rectangle(48, 10, 820, 38) });
        Controls.Add(new Label { Text = "ADMINISTRACIÓN  ·  CONFIGURACIÓN  ·  INTELIGENCIA DE AUDIO",
            Font = Palette.SmallBold, ForeColor = Palette.Muted, AutoSize = false,
            BackColor = Color.Black, TextAlign = ContentAlignment.MiddleLeft,
            Bounds = new Rectangle(50, 48, 820, 22) });
        var headerAccent = new Panel { BackColor = Palette.Magenta, Bounds = new Rectangle(28, 18, 4, 42) };
        Controls.Add(headerAccent);
        Controls.Add(new Label { Text = "SISTEMA  •  MANTENIMIENTO", Font = Palette.SmallBold,
            ForeColor = Palette.Green, BackColor = Palette.Card, TextAlign = ContentAlignment.MiddleCenter,
            AutoSize = false, Bounds = new Rectangle(930, 24, 270, 32) });
        AddLabel("Nombre de la empresa / operador", 48, 78);
        ConfigureText(_company, settings.CompanyName, 48, 104, 724);
        AddLabel("Nombre del establecimiento", 48, 150);
        ConfigureText(_venue, settings.VenueName, 48, 176, 724);

        AddLabel("COLA NORMAL · AUDIO", 48, 214);
        ConfigureNumber(_normalAudioCost, settings.NormalAudioCreditCost, 48, 236);
        AddLabel("COLA NORMAL · VIDEO / KARAOKE", 430, 214);
        ConfigureNumber(_normalVideoCost, settings.NormalVideoCreditCost, 430, 236);
        AddLabel("VIP / PREMIUM · AUDIO", 48, 292);
        ConfigureNumber(_vipAudioCost, settings.VipAudioCreditCost, 48, 314);
        AddLabel("VIP / PREMIUM · VIDEO / KARAOKE", 430, 292);
        ConfigureNumber(_vipVideoCost, settings.VipVideoCreditCost, 430, 314);

        AddLabel("CONTABILIDAD · CONFIGURACIÓN", 48, 366);
        AddLabel("PRECIO POR CRÉDITO (C$)", 48, 394);
        ConfigureDecimal(_pricePerCredit, settings.PricePerCredit, 48, 418, 250, 2, 0.01m, 10000m, 0.25m);
        AddLabel("PORCENTAJE PARA EL BAR (%)", 430, 394);
        ConfigureDecimal(_barOwnerPercent, settings.BarOwnerPercent, 430, 418, 250, 1, 0m, 100m, 1m);
        AddLabel("INICIAR REPRODUCCIÓN ALEATORIA TRAS (MINUTOS)", 48, 464);
        _idleRandomMinutes.Minimum = 1; _idleRandomMinutes.Maximum = 180;
        _idleRandomMinutes.Value = Math.Clamp(settings.IdleRandomMinutes, 1, 180);
        _idleRandomMinutes.Font = Palette.Body; _idleRandomMinutes.BackColor = Palette.Panel;
        _idleRandomMinutes.ForeColor = Palette.Cyan;
        _idleRandomMinutes.Bounds = new Rectangle(48, 488, 250, 42); _activeTab.Controls.Add(_idleRandomMinutes);
        AddLabel("CAMBIAR ÁLBUMES ALEATORIOS CADA (SEGUNDOS)", 430, 464);
        _idleAlbumShuffleSeconds.Minimum = 1; _idleAlbumShuffleSeconds.Maximum = 60;
        _idleAlbumShuffleSeconds.Value = Math.Clamp(settings.IdleAlbumShuffleSeconds, 1, 60);
        _idleAlbumShuffleSeconds.Font = Palette.Body; _idleAlbumShuffleSeconds.BackColor = Palette.Panel;
        _idleAlbumShuffleSeconds.ForeColor = Palette.Cyan;
        _idleAlbumShuffleSeconds.Bounds = new Rectangle(430, 488, 250, 42); _activeTab.Controls.Add(_idleAlbumShuffleSeconds);

        AddLabel("CARPETA DE MÚSICA · AUDIO / VIDEO / KARAOKE", 48, 540);
        _musicFolder.ReadOnly = true;
        ConfigureText(_musicFolder, settings.MusicFolderPath, 48, 564, 560);
        var browse = MakeButton("EXAMINAR", Palette.Cyan, 624, 560, 160, 46);
        browse.Click += (_, _) => SelectMusicFolder(); _activeTab.Controls.Add(browse);
        _processMusicButton = MakeButton("PROCESAR", Palette.Magenta, 48, 615, 190, 48);
        _processMusicButton.Click += async (_, _) => await ProcessMusicFolderAsync();
        _activeTab.Controls.Add(_processMusicButton);

        _scanSummary.Text = "Selecciona una carpeta y pulsa PROCESAR para analizar su contenido.";
        _scanSummary.ForeColor = Palette.Muted; _scanSummary.Font = Palette.Small;
        _scanSummary.AutoSize = false; _scanSummary.Bounds = new Rectangle(260, 610, 620, 58);
        _activeTab.Controls.Add(_scanSummary);

        _scanProgress.Bounds = new Rectangle(260, 676, 620, 14);
        _scanProgress.Minimum = 0; _scanProgress.Maximum = 100;
        _scanProgress.Style = ProgressBarStyle.Continuous; _scanProgress.Visible = false;
        _activeTab.Controls.Add(_scanProgress);

        _clearCatalogButton = MakeButton("LIMPIAR CATÁLOGO", Palette.Magenta, 48, 674, 190, 42);
        _clearCatalogButton.Click += (_, _) => ClearMusicCatalog();
        _activeTab.Controls.Add(_clearCatalogButton);

        _activeTab = _dashboardTab;
        AddLabel("DASHBOARD FINANCIERO · CONSULTA POR PERÍODO", 40, 22);
        AddLabel("FECHA INICIAL", 48, 48);
        ConfigureDate(_reportFrom, new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1), 48, 76);
        AddLabel("FECHA FINAL", 330, 48);
        ConfigureDate(_reportTo, DateTime.Today, 330, 76);
        var report = MakeButton("CONSULTAR REPORTE", Palette.Cyan, 610, 72, 280, 54);
        report.Click += (_, _) => QueryReport(); _activeTab.Controls.Add(report);
        var reset = MakeButton("RESETEAR ESTADÍSTICAS", Palette.Magenta, 910, 72, 258, 54);
        reset.Click += (_, _) => ResetStatistics(); _activeTab.Controls.Add(reset);
        report.TabIndex = 2; reset.TabIndex = 3; _reportFrom.TabIndex = 0; _reportTo.TabIndex = 1;
        BuildReportDashboard();
        _soundIntelligenceTab.BackColor = Color.Black;
        _soundIntelligenceTab.Controls.Add(new SoundIntelligenceControl { Dock = DockStyle.Fill, BackColor = Color.Black });
        _digitalSignageTab.BackColor = Color.Black;
        _digitalSignageTab.Controls.Add(new DigitalSignageControl { Dock = DockStyle.Fill, BackColor = Color.Black });
        _troubleshootingTab.BackColor = Color.Black;
        BuildTroubleshootingTab(settings);
        BuildLicensingTab();

        _creditsBalanceLabel.Text = $"Saldo actual de créditos: {settings.Credits:N0}";
        _creditsBalanceLabel.ForeColor = Palette.Green;
        _creditsBalanceLabel.Font = Palette.BodyBold;
        _creditsBalanceLabel.AutoSize = false;
        _creditsBalanceLabel.Bounds = new Rectangle(48, 866, 620, 28);
        Controls.Add(_creditsBalanceLabel);
        Controls.Add(new Label { Text = $"Base de datos: {databasePath}", ForeColor = Palette.Muted,
            Font = Palette.Small, AutoEllipsis = true, AutoSize = false,
            Bounds = new Rectangle(48, 900, 780, 24) });
        _saveButton.Text = "GUARDAR"; ConfigureActionButton(_saveButton, Palette.Green, 900, 878, 150, 58);
        _saveButton.Click += (_, _) => SaveAndClose(); Controls.Add(_saveButton);
        _cancelButton.Text = "CANCELAR"; ConfigureActionButton(_cancelButton, Palette.Magenta, 1064, 878, 152, 58);
        _cancelButton.DialogResult = DialogResult.Cancel; Controls.Add(_cancelButton);
        AcceptButton = _saveButton; CancelButton = _cancelButton;
        Shown += (_, _) => _company.Focus();
    }

    void BuildLicensingTab()
    {
        _activeTab = _licensingTab;
        _licensingTab.BackColor = Color.Black;
        AddLabel("ACTIVACIÓN OFFLINE · REGISTRO DE ESTE EQUIPO", 48, 34);
        _licensingTab.Controls.Add(new Label
        {
            Text = "La solicitud identifica esta PC y genera una huella v2 con identificadores de hardware protegidos mediante SHA-256.",
            Bounds = new Rectangle(48, 72, 1040, 48),
            BackColor = Color.Black,
            ForeColor = Palette.Muted,
            Font = Palette.Small,
            TextAlign = ContentAlignment.MiddleLeft
        });

        var computerName = new Label
        {
            Text = $"NOMBRE DE EQUIPO: {HardwareFingerprintService.GetComputerName()}",
            Bounds = new Rectangle(48, 142, 1040, 42),
            BackColor = Color.Black,
            ForeColor = Palette.Cyan,
            Font = Palette.BodyBold,
            TextAlign = ContentAlignment.MiddleLeft
        };
        _licensingTab.Controls.Add(computerName);

        var details = new Label
        {
            Text = "La huella se calcula al generar el archivo. El nombre de PC es informativo; la validación se realiza con los componentes de hardware.",
            Bounds = new Rectangle(48, 202, 1040, 42),
            BackColor = Color.Black,
            ForeColor = Palette.Muted,
            Font = Palette.Small,
            TextAlign = ContentAlignment.MiddleLeft
        };
        _licensingTab.Controls.Add(details);

        _licenseStatusLabel.Bounds = new Rectangle(48, 246, 1100, 54);
        _licenseStatusLabel.BackColor = Color.Black;
        _licenseStatusLabel.Font = Palette.BodyBold;
        _licenseStatusLabel.TextAlign = ContentAlignment.MiddleLeft;
        _licensingTab.Controls.Add(_licenseStatusLabel);
        RefreshLicenseStatusLabel();

        var generate = MakeButton("GENERAR SOLICITUD JSON", Palette.Cyan, 48, 322, 340, 58);
        generate.Click += (_, _) => GenerateActivationRequest();
        _licensingTab.Controls.Add(generate);

        var import = MakeButton("IMPORTAR LICENCIA JSON", Palette.Green, 430, 322, 340, 58);
        import.Click += (_, _) => ImportLicense();
        _licensingTab.Controls.Add(import);

        _licensingTab.Controls.Add(new Label
        {
            Text = "La activación se valida sin conexión. Si la licencia vence, Mantenimiento y esta pestaña permanecen disponibles.",
            Bounds = new Rectangle(48, 398, 1080, 48),
            BackColor = Color.Black,
            ForeColor = Palette.Muted,
            Font = Palette.Small,
            TextAlign = ContentAlignment.MiddleLeft
        });
    }

    void RefreshLicenseStatusLabel()
    {
        var status = LicenseRuntimeService.GetSnapshot(forceRefresh: true);
        _licenseStatusLabel.Text = $"{status.Label}  ·  {status.Message}";
        _licenseStatusLabel.ForeColor = status.State switch
        {
            LicenseRuntimeState.Trial or LicenseRuntimeState.Active => Palette.Green,
            LicenseRuntimeState.Grace => Color.Orange,
            _ => Palette.Magenta
        };
    }

    void ImportLicense()
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Seleccionar licencia RockolaNeon",
            Filter = "Licencia RockolaNeon (*.json)|*.json|Todos los archivos (*.*)|*.*",
            CheckFileExists = true,
            Multiselect = false
        };
        if (dialog.ShowDialog(this) != DialogResult.OK)
            return;

        try
        {
            var json = File.ReadAllText(dialog.FileName, System.Text.Encoding.UTF8);
            var status = LicenseRuntimeService.ImportLicense(json);
            RefreshLicenseStatusLabel();
            MessageBox.Show(this,
                $"Licencia verificada y guardada en el almacén protegido de Windows.\n\n{status.Message}",
                "Licencia importada", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            RefreshLicenseStatusLabel();
            MessageBox.Show(this,
                $"No se activó el equipo. La licencia anterior y el estado de prueba no fueron reemplazados.\n\n{ex.Message}",
                "No se pudo importar la licencia", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    void GenerateActivationRequest()
    {
        try
        {
            var json = ActivationRequestService.CreateJson();
            using var dialog = new SaveFileDialog
            {
                Title = "Guardar solicitud de activación RockolaNeon",
                Filter = "Solicitud RockolaNeon (*.json)|*.json",
                FileName = $"rockolaneon-request-{Environment.MachineName}.json",
                AddExtension = true,
                DefaultExt = "json"
            };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;

            File.WriteAllText(dialog.FileName, json, new System.Text.UTF8Encoding(false));
            MessageBox.Show(this,
                "Solicitud de activación generada. Envíe este JSON al operador para registrar la PC y emitir su licencia.",
                "Solicitud lista", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "No se pudo generar la solicitud",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    void BuildTroubleshootingTab(RockolaSettings settings)
    {
        _activeTab = _troubleshootingTab;
        AddLabel("REGISTROS DE DIAGNÓSTICO", 48, 28);
        AddLabel("Activa únicamente los eventos que quieras guardar. Cada categoría genera su propio archivo.", 48, 62);
        AddLabel("UBICACIÓN: %LOCALAPPDATA%\\RockolaNeon", 48, 94);

        ConfigureLogCheckbox(_logPlayback, "REPRODUCCIÓN · playback.log", settings.LogPlaybackEvents, 140,
            "Inicio y fin de canciones FREE, NORMAL y VIP, con artista, álbum y pista.");
        ConfigureLogCheckbox(_logQueues, "COLAS · queue.log", settings.LogQueueEvents, 220,
            "Solicitudes recibidas, prioridad, cantidad pendiente y orden de atención.");
        ConfigureLogCheckbox(_logCredits, "CRÉDITOS · credits.log", settings.LogCreditEvents, 300,
            "Validaciones, rechazos y descuentos efectuados al comenzar una pista pagada.");
        ConfigureLogCheckbox(_logIdle, "REPOSO / GRATUITA · idle-playback.log", settings.LogIdleEvents, 380,
            "Temporizador de reposo, bloqueos, selección e inicio de reproducción gratuita.");
        ConfigureLogCheckbox(_logErrors, "ERRORES · errors.log", settings.LogErrorEvents, 460,
            "Fallos de reproducción, registro, recuperación y excepciones relevantes.");
    }

    void ConfigureLogCheckbox(CheckBox checkbox, string title, bool enabled, int y, string description)
    {
        checkbox.Text = title;
        checkbox.Checked = enabled;
        checkbox.AutoSize = false;
        checkbox.Bounds = new Rectangle(60, y, 360, 42);
        checkbox.BackColor = Color.Black;
        checkbox.ForeColor = Palette.Cyan;
        checkbox.Font = Palette.BodyBold;
        checkbox.FlatStyle = FlatStyle.Flat;
        checkbox.FlatAppearance.BorderColor = Palette.Muted;
        checkbox.TabStop = true;
        _troubleshootingTab.Controls.Add(checkbox);

        _troubleshootingTab.Controls.Add(new Label
        {
            Text = description,
            Bounds = new Rectangle(440, y + 2, 680, 40),
            BackColor = Color.Black,
            ForeColor = Palette.Muted,
            Font = Palette.Small,
            TextAlign = ContentAlignment.MiddleLeft
        });
    }

    void DrawMaintenanceTab(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= _tabs.TabPages.Count) return;
        var selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
        var bounds = Rectangle.Inflate(e.Bounds, -5, -4);
        var fill = selected ? Palette.Card : Palette.Panel;
        using (var path = Palette.Round(bounds, 9))
        using (var brush = new SolidBrush(fill))
        using (var pen = new Pen(Color.FromArgb(65, Palette.Muted), 1f))
        {
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            e.Graphics.FillPath(brush, path);
            e.Graphics.DrawPath(pen, path);
        }

        TextRenderer.DrawText(e.Graphics, _tabs.TabPages[e.Index].Text,
            Palette.BodyBold, bounds,
            selected ? Palette.Ink : Palette.Muted,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
    }

    void AddLabel(string text, int x, int y) => _activeTab.Controls.Add(new Label { Text = text, BackColor = Color.Black,
        ForeColor = Palette.Muted, Font = Palette.SmallBold, AutoSize = true, Location = new Point(x, y) });

    void ConfigureText(TextBox box, string value, int x, int y, int width)
    {
        box.Text = value; box.Font = Palette.Body; box.BackColor = Color.FromArgb(10, 10, 14);
        box.ForeColor = Palette.Ink; box.BorderStyle = BorderStyle.FixedSingle;
        box.Bounds = new Rectangle(x, y, width, 46); box.TabStop = true;
        box.Enter += (_, _) => box.BackColor = Palette.Card;
        box.Leave += (_, _) => box.BackColor = Color.FromArgb(10, 10, 14);
        _activeTab.Controls.Add(box);
    }

    void ConfigureNumber(NumericUpDown control, int value, int x, int y)
    {
        control.Minimum = 1; control.Maximum = 100; control.Value = Math.Clamp(value, 1, 100);
        control.Font = Palette.Body; control.BackColor = Color.FromArgb(10, 10, 14); control.ForeColor = Palette.Cyan;
        control.Bounds = new Rectangle(x, y, 250, 46); control.TabStop = true;
        control.Enter += (_, _) => control.BackColor = Palette.Card;
        control.Leave += (_, _) => control.BackColor = Color.FromArgb(10, 10, 14);
        _activeTab.Controls.Add(control);
    }

    void ConfigureDecimal(NumericUpDown control, decimal value, int x, int y, int width,
        int decimals, decimal minimum, decimal maximum, decimal increment)
    {
        control.Maximum = maximum; control.Minimum = minimum; control.DecimalPlaces = decimals;
        control.Increment = increment; control.Value = Math.Clamp(value, minimum, maximum);
        control.Font = Palette.Body; control.BackColor = Palette.Panel; control.ForeColor = Palette.Cyan;
        control.Bounds = new Rectangle(x, y, width, 46); control.TabStop = true;
        control.Enter += (_, _) => control.BackColor = Palette.Card;
        control.Leave += (_, _) => control.BackColor = Palette.Panel;
        _activeTab.Controls.Add(control);
    }

    void ConfigureDate(DateTimePicker picker, DateTime value, int x, int y)
    {
        picker.Format = DateTimePickerFormat.Short;
        picker.Value = value;
        picker.Font = Palette.Body; picker.CalendarMonthBackground = Color.Black;
        picker.CalendarForeColor = Palette.Ink;
        picker.Bounds = new Rectangle(x, y, 250, 52); picker.Font = Palette.BodyBold;
        picker.TabStop = true; _activeTab.Controls.Add(picker);
        picker.GotFocus += (_, _) => picker.CalendarTitleBackColor = Palette.Panel;
    }

    void BuildReportDashboard()
    {
        _reportPanel.Bounds = new Rectangle(24, 136, 1144, 540);
        _reportPanel.BackColor = Color.Black;
        _reportPanel.Controls.Clear();
        _activeTab.Controls.Add(_reportPanel);

        AddReportCard("INGRESOS DEL PERÍODO", "Consulta un período para ver los resultados",
            Palette.Cyan, 0, 0, 560, 122, "income");
        AddReportCard("DISTRIBUCIÓN DE INGRESOS", "Bar: —   ·   Rockola Neon: —",
            Palette.Magenta, 584, 0, 560, 122, "split");

        AddReportCard("NORMAL · AUDIO", "0 pistas   ·   0 créditos   ·   C$ 0.00",
            Palette.Cyan, 0, 142, 560, 112, "normalAudio");
        AddReportCard("NORMAL · VIDEO / KARAOKE", "0 pistas   ·   0 créditos   ·   C$ 0.00",
            Palette.Cyan, 584, 142, 560, 112, "normalVideo");
        AddReportCard("VIP · AUDIO", "0 pistas   ·   0 créditos   ·   C$ 0.00",
            Palette.Purple, 0, 272, 560, 112, "vipAudio");
        AddReportCard("VIP · VIDEO / KARAOKE", "0 pistas   ·   0 créditos   ·   C$ 0.00",
            Palette.Purple, 584, 272, 560, 112, "vipVideo");

        var footer = new Label { Name = "reportFooter",
            Text = "CRÉDITOS Y ACTIVIDAD\nCargados: —   ·   Consumidos: —   ·   Aleatorias gratis: —\nSaldo inicial: —   →   Saldo final: —",
            BackColor = Palette.Card, ForeColor = Palette.Muted, Font = Palette.BodyBold,
            AutoSize = false, TextAlign = ContentAlignment.MiddleLeft,
            Bounds = new Rectangle(0, 404, 1144, 132), Padding = new Padding(18) };
        _reportPanel.Controls.Add(footer);
    }

    void AddReportCard(string heading, string detail, Color accent, int x, int y,
        int width, int height, string key)
    {
        var card = new Panel { Name = "card_" + key, Bounds = new Rectangle(x, y, width, height),
            BackColor = Palette.Card, BorderStyle = BorderStyle.FixedSingle };
        var stripe = new Panel { BackColor = accent, Bounds = new Rectangle(0, 0, 4, height) };
        var title = new Label { Text = heading, BackColor = Palette.Card, ForeColor = accent, Font = Palette.Title,
            AutoSize = false, Bounds = new Rectangle(18, 8, width - 34, 28) };
        var value = new Label { Name = "value_" + key, Text = detail, BackColor = Palette.Card, ForeColor = Palette.Ink,
            Font = Palette.BodyBold, AutoSize = false, AutoEllipsis = true,
            TextAlign = ContentAlignment.MiddleLeft, Bounds = new Rectangle(18, 38, width - 34, height - 46) };
        card.Controls.Add(stripe); card.Controls.Add(title); card.Controls.Add(value);
        _reportPanel.Controls.Add(card);
    }

    void SetReportValue(string key, string value)
    {
        var label = _reportPanel.Controls.Find("card_" + key, true)
            .SelectMany(control => control.Controls.Find("value_" + key, true)).FirstOrDefault();
        if (label is not null) label.Text = value;
    }

    void QueryReport()
    {
        try
        {
            if (_reportTo.Value.Date < _reportFrom.Value.Date)
            {
                MessageBox.Show(this, "La fecha final no puede ser anterior a la fecha inicial.",
                    "Período no válido", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var report = _database.GetFinanceReport(_reportFrom.Value.Date, _reportTo.Value.Date);
            SetReportValue("income", $"C$ {report.MoneyCollected:N2}   ·   {report.TopUpCredits:N0} créditos cargados");
            var barPercent = report.MoneyCollected > 0m ? report.BarShare / report.MoneyCollected * 100m : 0m;
            var rockolaPercent = report.MoneyCollected > 0m ? report.RockolaShare / report.MoneyCollected * 100m : 0m;
            SetReportValue("split", $"Bar  C$ {report.BarShare:N2} ({barPercent:N1}%)     |     Rockola Neon  C$ {report.RockolaShare:N2} ({rockolaPercent:N1}%)");
            SetReportValue("normalAudio", $"{report.NormalAudio.Tracks:N0} pistas   ·   {report.NormalAudio.Credits:N0} créditos   ·   C$ {report.NormalAudio.Equivalent:N2}");
            SetReportValue("normalVideo", $"{report.NormalVideo.Tracks:N0} pistas   ·   {report.NormalVideo.Credits:N0} créditos   ·   C$ {report.NormalVideo.Equivalent:N2}");
            SetReportValue("vipAudio", $"{report.VipAudio.Tracks:N0} pistas   ·   {report.VipAudio.Credits:N0} créditos   ·   C$ {report.VipAudio.Equivalent:N2}");
            SetReportValue("vipVideo", $"{report.VipVideo.Tracks:N0} pistas   ·   {report.VipVideo.Credits:N0} créditos   ·   C$ {report.VipVideo.Equivalent:N2}");
            var footer = _reportPanel.Controls.Find("reportFooter", true).FirstOrDefault();
            if (footer is not null)
                footer.Text = $"CRÉDITOS Y ACTIVIDAD · {_reportFrom.Value:dd/MM/yyyy}–{_reportTo.Value:dd/MM/yyyy}\nCargados: {report.TopUpCredits:N0}   ·   Consumidos: {report.ConsumedCredits:N0} (C$ {report.ConsumedEquivalent:N2})   ·   Aleatorias gratis: {report.RandomPlays:N0}\nSaldo inicial: {report.BalanceAtStart:N0}   →   Saldo final: {report.BalanceAtEnd:N0}";
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"No se pudo consultar el reporte: {ex.Message}", "Error del reporte",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    void ResetStatistics()
    {
        var answer = MessageBox.Show(this,
            "Esta acción eliminará definitivamente el historial estadístico y financiero anterior, " +
            "y pondrá los créditos disponibles en CERO. " +
            "La configuración y el catálogo no cambiarán. ¿Deseas continuar?",
            "Confirmar reinicio de estadísticas y créditos", MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
            MessageBoxDefaultButton.Button2);
        if (answer != DialogResult.Yes)
            return;

        try
        {
            _database.ResetStatisticsAndCredits();
            Settings = Settings with { Credits = 0 };
            _creditsBalanceLabel.Text = "Saldo actual de créditos: 0";
            CreditsReset?.Invoke(this, EventArgs.Empty);
            QueryReport();
            MessageBox.Show(this, "Estadísticas reiniciadas y créditos disponibles establecidos en cero.",
                "Reinicio completado", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"No se pudieron reiniciar las estadísticas y los créditos: {ex.Message}",
                "Error al reiniciar", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    Button MakeButton(string text, Color color, int x, int y, int width, int height)
    {
        var button = new Button
        {
            Text = text, Bounds = new Rectangle(x, y, width, height), FlatStyle = FlatStyle.Flat,
            BackColor = Palette.Card, ForeColor = color, Font = Palette.BodyBold, DialogResult = DialogResult.None,
            TabStop = true, FlatAppearance = { BorderSize = 1, BorderColor = Palette.Muted, MouseOverBackColor = Palette.Panel }
        };
        button.GotFocus += (_, _) => button.FlatAppearance.BorderColor = color;
        button.LostFocus += (_, _) => button.FlatAppearance.BorderColor = Palette.Muted;
        return button;
    }

    void ConfigureActionButton(Button button, Color accent, int x, int y, int width, int height)
    {
        button.Bounds = new Rectangle(x, y, width, height);
        button.FlatStyle = FlatStyle.Flat;
        button.FlatAppearance.BorderSize = 1;
        button.FlatAppearance.BorderColor = accent;
        button.BackColor = Palette.Card;
        button.ForeColor = accent;
        button.Font = Palette.BodyBold;
        button.TabStop = true;
        button.FlatAppearance.MouseOverBackColor = Palette.Card;
        button.GotFocus += (_, _) => button.FlatAppearance.BorderColor = accent;
        button.LostFocus += (_, _) => button.FlatAppearance.BorderColor = Palette.Muted;
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        var key = keyData & Keys.KeyCode;
        var control = (keyData & Keys.Control) == Keys.Control;
        if (control && key is Keys.Left or Keys.Right)
        {
            _tabs.SelectedTab = key == Keys.Right ? _dashboardTab : _configurationTab;
            FocusFirstOnSelectedTab();
            return true;
        }

        if (key is Keys.Left or Keys.Right or Keys.Up or Keys.Down)
        {
            var focused = FindFocusedControl(this);
            if (focused is NumericUpDown && key is Keys.Up or Keys.Down)
                return base.ProcessCmdKey(ref msg, keyData);
            if (focused is DateTimePicker)
                return base.ProcessCmdKey(ref msg, keyData);
            if (focused is TextBox && key is Keys.Left or Keys.Right)
                return base.ProcessCmdKey(ref msg, keyData);
            MoveFocus(key);
            return true;
        }

        if (key == Keys.Enter)
        {
            var focused = FindFocusedControl(this);
            if (focused is Button button)
            {
                button.PerformClick();
                return true;
            }
            if (focused is DateTimePicker)
                return base.ProcessCmdKey(ref msg, keyData);
            SelectNextControl(focused ?? ActiveControl, true, true, true, true);
            return true;
        }

        return base.ProcessCmdKey(ref msg, keyData);
    }

    static Control? FindFocusedControl(Control parent)
    {
        if (parent.Focused) return parent;
        foreach (Control child in parent.Controls)
        {
            var found = FindFocusedControl(child);
            if (found is not null) return found;
        }
        return null;
    }

    void FocusFirstOnSelectedTab()
    {
        var first = GetFocusableControls(_tabs.SelectedTab).FirstOrDefault();
        first?.Focus();
    }

    IEnumerable<Control> GetFocusableControls(Control parent)
    {
        foreach (Control child in parent.Controls)
        {
            if (child.Visible && child.Enabled && child.TabStop && child is not TabControl)
                yield return child;
            foreach (var nested in GetFocusableControls(child)) yield return nested;
        }
    }

    void MoveFocus(Keys direction)
    {
        var candidates = GetFocusableControls(_tabs.SelectedTab)
            .Concat(new Control[] { _saveButton, _cancelButton })
            .Where(x => x.Visible && x.Enabled && x.TabStop).Distinct().ToList();
        if (candidates.Count == 0) return;
        var current = FindFocusedControl(this);
        if (current is null || !candidates.Contains(current))
        {
            candidates[0].Focus();
            return;
        }

        var origin = current.RectangleToScreen(current.ClientRectangle);
        var ox = origin.Left + origin.Width / 2;
        var oy = origin.Top + origin.Height / 2;
        var ranked = candidates.Where(x => x != current).Select(x =>
        {
            var r = x.RectangleToScreen(x.ClientRectangle);
            var dx = r.Left + r.Width / 2 - ox;
            var dy = r.Top + r.Height / 2 - oy;
            var primary = direction switch
            {
                Keys.Left => -dx,
                Keys.Right => dx,
                Keys.Up => -dy,
                _ => dy
            };
            var secondary = direction is Keys.Left or Keys.Right ? Math.Abs(dy) : Math.Abs(dx);
            return new { Control = x, Primary = primary, Secondary = secondary };
        }).Where(x => x.Primary > 0)
          .OrderBy(x => x.Primary + x.Secondary * 1.8)
          .ToList();

        if (ranked.Count > 0)
        {
            ranked[0].Control.Focus();
            return;
        }

        if (direction == Keys.Right && _tabs.SelectedTab == _configurationTab)
        {
            _tabs.SelectedTab = _dashboardTab;
            FocusFirstOnSelectedTab();
            return;
        }
        if (direction == Keys.Left && _tabs.SelectedTab == _dashboardTab)
        {
            _tabs.SelectedTab = _configurationTab;
            FocusFirstOnSelectedTab();
            return;
        }

        var wrap = candidates.Where(x => x != current).Select(x =>
        {
            var r = x.RectangleToScreen(x.ClientRectangle);
            var primary = direction switch
            {
                Keys.Left => r.Left + r.Width / 2,
                Keys.Right => -(r.Left + r.Width / 2),
                Keys.Up => r.Top + r.Height / 2,
                _ => -(r.Top + r.Height / 2)
            };
            var secondary = direction is Keys.Left or Keys.Right
                ? Math.Abs(r.Top + r.Height / 2 - oy)
                : Math.Abs(r.Left + r.Width / 2 - ox);
            return new { Control = x, Primary = primary, Secondary = secondary };
        }).OrderBy(x => x.Primary + x.Secondary * 1.8).FirstOrDefault();
        wrap?.Control.Focus();
    }

    void SelectMusicFolder()
    {
        using var dialog = new FolderBrowserDialog { Description = "Selecciona la carpeta raíz que contiene la biblioteca musical.",
            UseDescriptionForTitle = true, ShowNewFolderButton = false,
            InitialDirectory = Directory.Exists(_musicFolder.Text) ? _musicFolder.Text : Environment.GetFolderPath(Environment.SpecialFolder.MyMusic) };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        _musicFolder.Text = dialog.SelectedPath;
        ImportedLibrary?.DisposeCovers(); ImportedLibrary = null;
        _scanSummary.ForeColor = Palette.Muted;
        _scanSummary.Text = "Carpeta seleccionada. Pulsa PROCESAR para validar e importar el catálogo.";
    }

    async Task ProcessMusicFolderAsync()
    {
        if (string.IsNullOrWhiteSpace(_musicFolder.Text) || !Directory.Exists(_musicFolder.Text))
        {
            MessageBox.Show(this, "Selecciona una carpeta musical válida antes de procesar.",
                "Carpeta requerida", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        ImportedLibrary?.DisposeCovers();
        ImportedLibrary = null;
        _processMusicButton.Enabled = false;
        _clearCatalogButton.Enabled = false;
        _scanProgress.Value = 0;
        _scanProgress.Visible = true;
        _scanSummary.ForeColor = Palette.Muted;
        _scanSummary.Text = "Buscando archivos multimedia...";
        var progress = new Progress<LibraryScanProgress>(state =>
        {
            var percent = state.FilesFound > 0
                ? (int)Math.Round(state.FilesProcessed * 100d / state.FilesFound)
                : 0;
            _scanProgress.Value = Math.Clamp(percent, 0, 100);
            _scanSummary.Text = state.Phase == "Buscando archivos"
                ? $"BUSCANDO · {state.FilesFound:N0} archivos multimedia encontrados..."
                : $"PROCESANDO · {state.FilesProcessed:N0} de {state.FilesFound:N0} archivos · {state.Skipped:N0} omitidos.";
        });

        try
        {
            var result = await Task.Run(() => MusicLibrary.ScanFolder(_musicFolder.Text, progress));
            ImportedLibrary = result;
            var artists = result.Albums.Select(a => a.Artist.Trim()).Where(a => !string.IsNullOrWhiteSpace(a))
                .Distinct(StringComparer.CurrentCultureIgnoreCase).Count();
            var tracks = result.Albums.Sum(a => a.Tracks.Count);
            _scanProgress.Value = 100;
            _scanSummary.ForeColor = Palette.Green;
            _scanSummary.Text = $"ANÁLISIS COMPLETADO · {tracks:N0} archivos procesados · {artists:N0} artistas · " +
                $"{result.Albums.Count:N0} álbumes · {result.Skipped:N0} omitidos.\nEl catálogo anterior se reemplazará al guardar.";
        }
        catch (Exception ex)
        {
            _scanSummary.ForeColor = Color.Orange;
            _scanSummary.Text = $"NO SE IMPORTÓ. El catálogo actual permanece intacto.\n{ex.Message}";
            MessageBox.Show(this, ex.Message, "No se pudo procesar la carpeta", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            _processMusicButton.Enabled = true;
            _clearCatalogButton.Enabled = true;
        }
    }

    void ClearMusicCatalog()
    {
        var answer = MessageBox.Show(this,
            "Se eliminarán todos los álbumes y pistas registrados en el catálogo. " +
            "No se borrarán archivos multimedia del disco ni se modificarán la configuración, los créditos, " +
            "la contabilidad o los perfiles de Sound Intelligence. Esta acción no se puede deshacer.\n\n¿Deseas continuar?",
            "Confirmar limpieza del catálogo", MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
            MessageBoxDefaultButton.Button2);
        if (answer != DialogResult.Yes)
            return;

        try
        {
            _database.ClearCatalog();
            CatalogWasCleared = true;
            ImportedLibrary?.DisposeCovers();
            ImportedLibrary = new LibraryLoad
            {
                Albums = [],
                Folder = _musicFolder.Text,
                IsDemo = false,
                Skipped = 0
            };
            _scanSummary.ForeColor = Palette.Green;
            _scanSummary.Text = "CATÁLOGO LIMPIADO · La configuración, los créditos y la contabilidad se conservaron.";
            CatalogCleared?.Invoke(this, EventArgs.Empty);
            _scanProgress.Value = 0;
            _scanProgress.Visible = false;
            MessageBox.Show(this, "El catálogo quedó vacío. Mantenimiento permanecerá abierto. " +
                "Ya puedes volver a seleccionar la carpeta y procesar la biblioteca.",
                "Catálogo limpiado", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"No se pudo limpiar el catálogo. No se completó la operación.\n{ex.Message}",
                "Error al limpiar catálogo", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    void SaveAndClose()
    {
        if (string.IsNullOrWhiteSpace(_company.Text) || string.IsNullOrWhiteSpace(_venue.Text))
        {
            MessageBox.Show(this, "Completa el nombre de la empresa y del establecimiento.", "Datos requeridos",
                MessageBoxButtons.OK, MessageBoxIcon.Warning); return;
        }
        if (!string.IsNullOrWhiteSpace(_musicFolder.Text) && !Directory.Exists(_musicFolder.Text))
        {
            MessageBox.Show(this, "La carpeta de música seleccionada ya no está disponible.", "Carpeta no válida",
                MessageBoxButtons.OK, MessageBoxIcon.Warning); return;
        }
        Settings = Settings with { CompanyName = _company.Text.Trim(), VenueName = _venue.Text.Trim(),
            NormalAudioCreditCost = (int)_normalAudioCost.Value, NormalVideoCreditCost = (int)_normalVideoCost.Value,
            VipAudioCreditCost = (int)_vipAudioCost.Value, VipVideoCreditCost = (int)_vipVideoCost.Value,
            MusicFolderPath = _musicFolder.Text.Trim(),
            PricePerCredit = _pricePerCredit.Value,
            BarOwnerPercent = _barOwnerPercent.Value,
            IdleRandomMinutes = (int)_idleRandomMinutes.Value,
            IdleAlbumShuffleSeconds = (int)_idleAlbumShuffleSeconds.Value,
            LogPlaybackEvents = _logPlayback.Checked,
            LogQueueEvents = _logQueues.Checked,
            LogCreditEvents = _logCredits.Checked,
            LogIdleEvents = _logIdle.Checked,
            LogErrorEvents = _logErrors.Checked };
        DialogResult = DialogResult.OK; Close();
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        if (DialogResult != DialogResult.OK) ImportedLibrary?.DisposeCovers();
        base.OnFormClosed(e);
    }
}
