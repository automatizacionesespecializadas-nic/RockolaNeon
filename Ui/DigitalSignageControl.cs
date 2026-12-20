using RockolaNeon.Models;
using RockolaNeon.Services;

namespace RockolaNeon.Ui;

sealed class DigitalSignageControl : UserControl
{
    readonly CheckBox _enabled = new();
    readonly TextBox _folder = new();
    readonly NumericUpDown _seconds = new();
    readonly ComboBox _order = new();
    readonly Label _summary = new();
    readonly Label _status = new();

    public DigitalSignageControl()
    {
        BackColor = Color.Black;
        ForeColor = Palette.Ink;
        var settings = DigitalSignageService.LoadSettings();

        Controls.Add(MakeLabel("SEÑALIZACIÓN DIGITAL", 28, 20, 700, 40, 22, Palette.Cyan, true));
        Controls.Add(MakeLabel(
            "CONTENIDO PROMOCIONAL EN LA SEGUNDA PANTALLA · INDEPENDIENTE DE LA REPRODUCCIÓN",
            30, 62, 1050, 24, 10, Palette.Muted, true));

        _enabled.Text = "Activar señalización digital";
        _enabled.Checked = settings.Enabled;
        ConfigureCheck(_enabled, 32, 112, 500);

        Controls.Add(MakeLabel("CARPETA DE CONTENIDO", 30, 176, 500, 22, 10, Palette.Muted, true));
        _folder.Text = settings.ContentFolder;
        _folder.ReadOnly = true;
        _folder.Bounds = new Rectangle(30, 204, 790, 42);
        _folder.BackColor = Color.FromArgb(12, 10, 16);
        _folder.ForeColor = Color.White;
        _folder.BorderStyle = BorderStyle.FixedSingle;
        _folder.Font = Palette.Body;
        Controls.Add(_folder);

        var browse = MakeButton("EXAMINAR", Palette.Cyan, 838, 202, 150, 46);
        browse.Click += (_, _) => BrowseFolder();
        Controls.Add(browse);
        var open = MakeButton("ABRIR CARPETA", Palette.Magenta, 1004, 202, 180, 46);
        open.Click += (_, _) => OpenFolder();
        Controls.Add(open);

        Controls.Add(MakeLabel("CAMBIAR IMAGEN CADA (SEGUNDOS)", 30, 276, 440, 22, 10, Palette.Muted, true));
        _seconds.Minimum = 5;
        _seconds.Maximum = 60;
        _seconds.Value = Math.Clamp(settings.RotationSeconds, 5, 60);
        _seconds.Bounds = new Rectangle(30, 304, 220, 44);
        _seconds.Font = Palette.Body;
        _seconds.BackColor = Color.FromArgb(12, 10, 16);
        _seconds.ForeColor = Palette.Cyan;
        Controls.Add(_seconds);

        Controls.Add(MakeLabel("ORDEN DE REPRODUCCIÓN", 310, 276, 440, 22, 10, Palette.Muted, true));
        _order.DropDownStyle = ComboBoxStyle.DropDownList;
        _order.Items.Add("Secuencial");
        _order.Items.Add("Aleatorio");
        _order.SelectedIndex = settings.RandomOrder ? 1 : 0;
        _order.Bounds = new Rectangle(310, 304, 280, 44);
        _order.Font = Palette.Body;
        _order.BackColor = Color.FromArgb(12, 10, 16);
        _order.ForeColor = Palette.Cyan;
        Controls.Add(_order);

        var save = MakeButton("GUARDAR CONFIGURACIÓN", Palette.Green, 30, 382, 270, 52);
        save.Click += (_, _) => SaveSettings();
        Controls.Add(save);
        var refresh = MakeButton("ACTUALIZAR INVENTARIO", Palette.Magenta, 318, 382, 270, 52);
        refresh.Click += (_, _) => RefreshSummary();
        Controls.Add(refresh);

        _summary.Bounds = new Rectangle(30, 468, 1120, 54);
        _summary.ForeColor = Palette.Cyan;
        _summary.BackColor = Color.Black;
        _summary.Font = Palette.BodyBold;
        Controls.Add(_summary);

        _status.Bounds = new Rectangle(30, 540, 1120, 78);
        _status.ForeColor = Palette.Ink;
        _status.BackColor = Color.FromArgb(12, 10, 16);
        _status.Font = Palette.Body;
        _status.Padding = new Padding(12);
        Controls.Add(_status);

        Controls.Add(MakeLabel(
            "FORMATOS: JPG, JPEG, PNG y MP4 (H.264 recomendado). Las imágenes se ajustan sin deformarse. " +
            "Los videos promocionales con audio solo se reproducen cuando no hay música; al iniciar una canción se detienen. " +
            "Las imágenes pueden mostrarse durante música pagada o gratis, pero no durante videos musicales ni karaoke.",
            30, 642, 1120, 72, 9, Palette.Muted, false));

        RefreshSummary();
    }

    static Label MakeLabel(string text, int x, int y, int width, int height, float size, Color color, bool bold)
        => new()
        {
            Text = text,
            Bounds = new Rectangle(x, y, width, height),
            ForeColor = color,
            BackColor = Color.Black,
            Font = Palette.FontOf("Bahnschrift", size, bold ? FontStyle.Bold : FontStyle.Regular),
            AutoEllipsis = true
        };

    void ConfigureCheck(CheckBox check, int x, int y, int width)
    {
        check.Bounds = new Rectangle(x, y, width, 42);
        check.ForeColor = Palette.Ink;
        check.BackColor = Color.Black;
        check.Font = Palette.BodyBold;
        check.FlatStyle = FlatStyle.Flat;
        check.TabStop = true;
        Controls.Add(check);
    }

    Button MakeButton(string text, Color color, int x, int y, int width, int height)
    {
        var button = new Button { Text = text, Bounds = new Rectangle(x, y, width, height) };
        button.FlatStyle = FlatStyle.Flat;
        button.FlatAppearance.BorderSize = 1;
        button.FlatAppearance.BorderColor = color;
        button.BackColor = Color.FromArgb(12, 10, 16);
        button.ForeColor = color;
        button.Font = Palette.BodyBold;
        button.TabStop = true;
        Controls.Add(button);
        return button;
    }

    void BrowseFolder()
    {
        using var dialog = new FolderBrowserDialog
        {
            Description = "Selecciona la carpeta que contiene menús, promociones, platos, eventos y anuncios.",
            UseDescriptionForTitle = true,
            ShowNewFolderButton = true,
            InitialDirectory = Directory.Exists(_folder.Text) ? _folder.Text :
                DigitalSignageSettings.Default.ContentFolder
        };
        if (dialog.ShowDialog(FindForm()) != DialogResult.OK)
            return;
        _folder.Text = dialog.SelectedPath;
        RefreshSummary();
    }

    void OpenFolder()
    {
        try
        {
            Directory.CreateDirectory(_folder.Text);
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = _folder.Text,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            _status.Text = ex.Message;
        }
    }

    void SaveSettings()
    {
        try
        {
            if (string.IsNullOrWhiteSpace(_folder.Text))
                throw new InvalidOperationException("Selecciona una carpeta de contenido.");
            var settings = new DigitalSignageSettings(
                _enabled.Checked,
                _folder.Text.Trim(),
                (int)_seconds.Value,
                _order.SelectedIndex == 1);
            DigitalSignageService.SaveSettings(settings);
            _status.Text = "Configuración guardada. Los cambios se aplican automáticamente en la segunda pantalla.";
            RefreshSummary();
        }
        catch (Exception ex)
        {
            _status.Text = "No se pudo guardar la configuración: " + ex.Message;
        }
    }

    void RefreshSummary()
    {
        try
        {
            var files = DigitalSignageService.GetImages(_folder.Text);
            var videos = DigitalSignageService.CountVideos(_folder.Text);
            _summary.Text = $"IMÁGENES: {files.Length:N0}   ·   VIDEOS MP4: {videos:N0}   ·   INTERVALO: {(int)_seconds.Value} SEGUNDOS   ·   MODO: {(_order.SelectedIndex == 1 ? "ALEATORIO" : "SECUENCIAL")}";
            _status.Text = files.Length == 0
                ? (videos == 0 ? "La carpeta está vacía. Agrega imágenes JPG, JPEG, PNG o videos MP4." : $"Inventario actualizado. {videos:N0} videos MP4 listos; se reproducirán únicamente cuando no haya música.")
                : $"Inventario actualizado. {files.Length:N0} imágenes y {videos:N0} videos MP4 listos. Los videos solo se reproducen cuando no hay música.";
        }
        catch (Exception ex)
        {
            _summary.Text = "No se pudo leer la carpeta de contenido.";
            _status.Text = ex.Message;
        }
    }
}