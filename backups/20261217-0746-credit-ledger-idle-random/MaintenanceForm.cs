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

    public RockolaSettings Settings { get; private set; }
    public LibraryLoad? ImportedLibrary { get; private set; }

    public MaintenanceForm(RockolaSettings settings, string databasePath)
    {
        Settings = settings;
        Text = "MANTENIMIENTO · ROCKOLA NEON";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false;
        ClientSize = new Size(820, 760);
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

        AddLabel("CARPETA DE MÚSICA · AUDIO / VIDEO / KARAOKE", 48, 402);
        _musicFolder.ReadOnly = true;
        ConfigureText(_musicFolder, settings.MusicFolderPath, 48, 428, 560);
        var browse = MakeButton("EXAMINAR", Palette.Cyan, 624, 426, 148, 40);
        browse.Click += (_, _) => SelectMusicFolder(); Controls.Add(browse);
        var process = MakeButton("PROCESAR", Palette.Magenta, 48, 486, 180, 42);
        process.Click += (_, _) => ProcessMusicFolder(); Controls.Add(process);
        _scanSummary.Text = "Selecciona una carpeta y pulsa PROCESAR para analizar su contenido.";
        _scanSummary.ForeColor = Palette.Muted; _scanSummary.Font = Palette.Small;
        _scanSummary.AutoSize = false; _scanSummary.Bounds = new Rectangle(250, 482, 522, 64);
        Controls.Add(_scanSummary);

        Controls.Add(new Label { Text = $"Saldo actual de créditos: {settings.Credits:N0}",
            ForeColor = Palette.Green, Font = Palette.BodyBold, AutoSize = false,
            Bounds = new Rectangle(48, 568, 724, 28) });
        Controls.Add(new Label { Text = $"Base de datos: {databasePath}", ForeColor = Palette.Muted,
            Font = Palette.Small, AutoEllipsis = true, AutoSize = false,
            Bounds = new Rectangle(48, 604, 724, 28) });
        var save = MakeButton("GUARDAR", Palette.Green, 470, 680, 150, 42);
        save.Click += (_, _) => SaveAndClose(); Controls.Add(save);
        var cancel = MakeButton("CANCELAR", Palette.Magenta, 630, 680, 142, 42);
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
            MusicFolderPath = _musicFolder.Text.Trim() };
        DialogResult = DialogResult.OK; Close();
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        if (DialogResult != DialogResult.OK) ImportedLibrary?.DisposeCovers();
        base.OnFormClosed(e);
    }
}
