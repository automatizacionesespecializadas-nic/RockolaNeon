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
    readonly NumericUpDown _pricePerCredit = new();
    readonly NumericUpDown _barOwnerPercent = new();
    readonly NumericUpDown _idleRandomMinutes = new();
    readonly DateTimePicker _reportFrom = new();
    readonly DateTimePicker _reportTo = new();
    readonly Label _reportSummary = new();
    readonly RockolaDatabase _database;

    public RockolaSettings Settings { get; private set; }
    public LibraryLoad? ImportedLibrary { get; private set; }

    public MaintenanceForm(RockolaSettings settings, RockolaDatabase database)
    {
        Settings = settings;
        _database = database;
        var databasePath = database.DatabasePath;
        Text = "MANTENIMIENTO · ROCKOLA NEON";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false;
        ClientSize = new Size(820, 1040);
        BackColor = Palette.Bg; ForeColor = Palette.Ink; Font = Palette.Body; KeyPreview = true;

        Controls.Add(new Label { Text = "MANTENIMIENTO", Font = Palette.FontOf("Bahnschrift", 25, FontStyle.Bold),
            ForeColor = Palette.Cyan, AutoSize = false, TextAlign = ContentAlignment.MiddleCenter,
            Bounds = new Rectangle(30, 16, 760, 48) });
        AddLabel("Nombre de la empresa / operador", 48, 78);
        ConfigureText(_company, settings.CompanyName, 48, 104, 724);
        AddLabel("Nombre del establecimiento", 48, 150);
        ConfigureText(_venue, settings.VenueName, 48, 176, 724);

        AddLabel("COLA NORMAL · AUDIO", 48, 232);
        ConfigureNumber(_normalAudioCost, settings.NormalAudioCreditCost, 48, 258);
        AddLabel("COLA NORMAL · VIDEO / KARAOKE", 430, 232);
        ConfigureNumber(_normalVideoCost, settings.NormalVideoCreditCost, 430, 258);
        AddLabel("VIP / PREMIUM · AUDIO", 48, 316);
        ConfigureNumber(_vipAudioCost, settings.VipAudioCreditCost, 48, 342);
        AddLabel("VIP / PREMIUM · VIDEO / KARAOKE", 430, 316);
        ConfigureNumber(_vipVideoCost, settings.VipVideoCreditCost, 430, 342);

        AddLabel("CONTABILIDAD · CONFIGURACIÓN", 48, 400);
        AddLabel("PRECIO POR CRÉDITO (C$)", 48, 430);
        ConfigureDecimal(_pricePerCredit, settings.PricePerCredit, 48, 454, 250, 2, 0.01m, 10000m, 0.25m);
        AddLabel("PORCENTAJE PARA EL BAR (%)", 430, 430);
        ConfigureDecimal(_barOwnerPercent, settings.BarOwnerPercent, 430, 454, 250, 1, 0m, 100m, 1m);
        AddLabel("INICIAR REPRODUCCIÓN ALEATORIA TRAS (MINUTOS)", 48, 506);
        _idleRandomMinutes.Minimum = 1; _idleRandomMinutes.Maximum = 180;
        _idleRandomMinutes.Value = Math.Clamp(settings.IdleRandomMinutes, 1, 180);
        _idleRandomMinutes.Font = Palette.Body; _idleRandomMinutes.BackColor = Palette.Panel;
        _idleRandomMinutes.ForeColor = Palette.Cyan;
        _idleRandomMinutes.Bounds = new Rectangle(48, 530, 250, 38); Controls.Add(_idleRandomMinutes);

        AddLabel("CARPETA DE MÚSICA · AUDIO / VIDEO / KARAOKE", 48, 580);
        _musicFolder.ReadOnly = true;
        ConfigureText(_musicFolder, settings.MusicFolderPath, 48, 606, 560);
        var browse = MakeButton("EXAMINAR", Palette.Cyan, 624, 604, 148, 40);
        browse.Click += (_, _) => SelectMusicFolder(); Controls.Add(browse);
        var process = MakeButton("PROCESAR", Palette.Magenta, 48, 660, 180, 42);
        process.Click += (_, _) => ProcessMusicFolder(); Controls.Add(process);
        _scanSummary.Text = "Selecciona una carpeta y pulsa PROCESAR para analizar su contenido.";
        _scanSummary.ForeColor = Palette.Muted; _scanSummary.Font = Palette.Small;
        _scanSummary.AutoSize = false; _scanSummary.Bounds = new Rectangle(250, 656, 522, 64);
        Controls.Add(_scanSummary);

        AddLabel("REPORTE CONTABLE · PERÍODO", 48, 742);
        ConfigureDate(_reportFrom, new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1), 48, 770);
        ConfigureDate(_reportTo, DateTime.Today, 300, 770);
        AddLabel("DESDE", 48, 750);
        AddLabel("HASTA", 300, 750);
        var report = MakeButton("CONSULTAR REPORTE", Palette.Cyan, 550, 768, 222, 40);
        report.Click += (_, _) => QueryReport(); Controls.Add(report);
        _reportSummary.Text = "Selecciona el período y pulsa CONSULTAR REPORTE.";
        _reportSummary.ForeColor = Palette.Ink; _reportSummary.Font = Palette.Small;
        _reportSummary.AutoSize = false; _reportSummary.Bounds = new Rectangle(48, 818, 724, 108);
        _reportSummary.BorderStyle = BorderStyle.FixedSingle;
        _reportSummary.BackColor = Palette.Panel; _reportSummary.Padding = new Padding(10);
        Controls.Add(_reportSummary);

        Controls.Add(new Label { Text = $"Saldo actual de créditos: {settings.Credits:N0}",
            ForeColor = Palette.Green, Font = Palette.BodyBold, AutoSize = false,
            Bounds = new Rectangle(48, 930, 724, 24) });
        Controls.Add(new Label { Text = $"Base de datos: {databasePath}", ForeColor = Palette.Muted,
            Font = Palette.Small, AutoEllipsis = true, AutoSize = false,
            Bounds = new Rectangle(48, 958, 724, 24) });
        var save = MakeButton("GUARDAR", Palette.Green, 470, 990, 150, 42);
        save.Click += (_, _) => SaveAndClose(); Controls.Add(save);
        var cancel = MakeButton("CANCELAR", Palette.Magenta, 630, 990, 142, 42);
        cancel.DialogResult = DialogResult.Cancel; Controls.Add(cancel);
        AcceptButton = save; CancelButton = cancel;
    }

    void AddLabel(string text, int x, int y) => Controls.Add(new Label { Text = text,
        ForeColor = Palette.Muted, Font = Palette.SmallBold, AutoSize = true, Location = new Point(x, y) });

    void ConfigureText(TextBox box, string value, int x, int y, int width)
    {
        box.Text = value; box.Font = Palette.Body; box.BackColor = Palette.Panel;
        box.ForeColor = Palette.Ink; box.BorderStyle = BorderStyle.FixedSingle;
        box.Bounds = new Rectangle(x, y, width, 38); Controls.Add(box);
    }

    void ConfigureNumber(NumericUpDown control, int value, int x, int y)
    {
        control.Minimum = 1; control.Maximum = 100; control.Value = Math.Clamp(value, 1, 100);
        control.Font = Palette.Body; control.BackColor = Palette.Panel; control.ForeColor = Palette.Cyan;
        control.Bounds = new Rectangle(x, y, 250, 38); Controls.Add(control);
    }

    void ConfigureDecimal(NumericUpDown control, decimal value, int x, int y, int width,
        int decimals, decimal minimum, decimal maximum, decimal increment)
    {
        control.Maximum = maximum; control.Minimum = minimum; control.DecimalPlaces = decimals;
        control.Increment = increment; control.Value = Math.Clamp(value, minimum, maximum);
        control.Font = Palette.Body; control.BackColor = Palette.Panel; control.ForeColor = Palette.Cyan;
        control.Bounds = new Rectangle(x, y, width, 38); Controls.Add(control);
    }

    void ConfigureDate(DateTimePicker picker, DateTime value, int x, int y)
    {
        picker.Format = DateTimePickerFormat.Short;
        picker.Value = value;
        picker.Font = Palette.Body; picker.CalendarMonthBackground = Palette.Panel;
        picker.CalendarForeColor = Palette.Ink;
        picker.Bounds = new Rectangle(x, y, 220, 36); Controls.Add(picker);
    }

    void QueryReport()
    {
        try
        {
            var report = _database.GetFinanceReport(_reportFrom.Value.Date, _reportTo.Value.Date);
            static string Category(string name, ConsumptionReport item) =>
                $"{name}: {item.Tracks:N0} pistas / {item.Credits:N0} créditos / C$ {item.Equivalent:N2}";
            _reportSummary.ForeColor = Palette.Ink;
            _reportSummary.Text = string.Join(Environment.NewLine,
            new[]
            {
                $"PERÍODO: {_reportFrom.Value:dd/MM/yyyy} A {_reportTo.Value:dd/MM/yyyy}  ·  CRÉDITOS INGRESADOS: {report.TopUpCredits:N0}  ·  RECAUDACIÓN: C$ {report.MoneyCollected:N2}",
                $"REPARTO: BAR C$ {report.BarShare:N2}  ·  ROCKOLA NEON C$ {report.RockolaShare:N2}",
                $"CONSUMO: {report.ConsumedCredits:N0} créditos  ·  EQUIVALENTE: C$ {report.ConsumedEquivalent:N2}",
                Category("NORMAL AUDIO", report.NormalAudio) + "  |  " + Category("NORMAL VIDEO/KARAOKE", report.NormalVideo),
                Category("VIP AUDIO", report.VipAudio) + "  |  " + Category("VIP VIDEO/KARAOKE", report.VipVideo),
                $"ALEATORIAS GRATUITAS: {report.RandomPlays:N0}  ·  SALDO INICIAL: {report.BalanceAtStart:N0}  ·  SALDO FINAL: {report.BalanceAtEnd:N0}"
            });
        }
        catch (Exception ex)
        {
            _reportSummary.ForeColor = Color.Orange;
            _reportSummary.Text = $"No se pudo consultar el reporte: {ex.Message}";
        }
    }

    Button MakeButton(string text, Color color, int x, int y, int width, int height) => new()
    {
        Text = text, Bounds = new Rectangle(x, y, width, height), FlatStyle = FlatStyle.Flat,
        BackColor = Palette.Panel, ForeColor = color, Font = Palette.BodyBold, DialogResult = DialogResult.None
    };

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

    void ProcessMusicFolder()
    {
        ImportedLibrary?.DisposeCovers();
        ImportedLibrary = null;
        try
        {
            var result = MusicLibrary.ScanFolder(_musicFolder.Text);
            ImportedLibrary?.DisposeCovers(); ImportedLibrary = result;
            var artists = result.Albums.Select(a => a.Artist.Trim()).Where(a => !string.IsNullOrWhiteSpace(a))
                .Distinct(StringComparer.CurrentCultureIgnoreCase).Count();
            var songs = result.Albums.Sum(a => a.Tracks.Count);
            _scanSummary.ForeColor = Palette.Green;
            _scanSummary.Text = $"ANÁLISIS COMPLETADO · {artists:N0} artistas · {result.Albums.Count:N0} álbumes · {songs:N0} canciones · {result.Skipped:N0} archivos omitidos.\nEl catálogo anterior se reemplazará únicamente al guardar correctamente.";
        }
        catch (Exception ex)
        {
            _scanSummary.ForeColor = Color.Orange;
            _scanSummary.Text = $"NO SE IMPORTÓ. El catálogo actual permanece intacto.\n{ex.Message}";
            MessageBox.Show(this, ex.Message, "No se pudo procesar la carpeta", MessageBoxButtons.OK, MessageBoxIcon.Warning);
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
            IdleRandomMinutes = (int)_idleRandomMinutes.Value };
        DialogResult = DialogResult.OK; Close();
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        if (DialogResult != DialogResult.OK) ImportedLibrary?.DisposeCovers();
        base.OnFormClosed(e);
    }
}
