using RockolaNeon.Services;
using RockolaNeon.Ui;

namespace RockolaNeon;

sealed class MaintenanceForm : Form
{
    readonly TextBox _company = new();
    readonly TextBox _venue = new();
    readonly NumericUpDown _audioCost = new();
    readonly NumericUpDown _videoCost = new();

    public RockolaSettings Settings { get; private set; }

    public MaintenanceForm(RockolaSettings settings, string databasePath)
    {
        Settings = settings;
        Text = "MANTENIMIENTO · ROCKOLA NEON";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(760, 520);
        BackColor = Palette.Bg;
        ForeColor = Palette.Ink;
        Font = Palette.Body;
        KeyPreview = true;

        var heading = new Label
        {
            Text = "MANTENIMIENTO",
            Font = Palette.FontOf("Bahnschrift", 25, FontStyle.Bold),
            ForeColor = Palette.Cyan,
            AutoSize = false,
            TextAlign = ContentAlignment.MiddleCenter,
            Bounds = new Rectangle(30, 20, 700, 48)
        };
        Controls.Add(heading);

        AddLabel("Nombre de la empresa / operador", 48, 100);
        ConfigureText(_company, settings.CompanyName, 48, 130, 664);
        AddLabel("Nombre del establecimiento", 48, 190);
        ConfigureText(_venue, settings.VenueName, 48, 220, 664);

        AddLabel("Créditos por canción de AUDIO", 48, 280);
        ConfigureNumber(_audioCost, settings.AudioCreditCost, 48, 310);
        AddLabel("Créditos por archivo de VIDEO", 390, 280);
        ConfigureNumber(_videoCost, settings.VideoCreditCost, 390, 310);

        var credits = new Label
        {
            Text = $"Saldo actual de créditos: {settings.Credits:N0}",
            ForeColor = Palette.Green,
            Font = Palette.BodyBold,
            AutoSize = false,
            Bounds = new Rectangle(48, 365, 664, 30)
        };
        Controls.Add(credits);

        var database = new Label
        {
            Text = $"Base de datos: {databasePath}",
            ForeColor = Palette.Muted,
            Font = Palette.Small,
            AutoEllipsis = true,
            AutoSize = false,
            Bounds = new Rectangle(48, 402, 664, 28)
        };
        Controls.Add(database);

        var save = MakeButton("GUARDAR", Palette.Green, 390);
        save.Click += (_, _) => SaveAndClose();
        var cancel = MakeButton("CANCELAR", Palette.Magenta, 550);
        cancel.DialogResult = DialogResult.Cancel;
        Controls.Add(save);
        Controls.Add(cancel);
        AcceptButton = save;
        CancelButton = cancel;
    }

    void AddLabel(string text, int x, int y)
    {
        Controls.Add(new Label
        {
            Text = text,
            ForeColor = Palette.Muted,
            Font = Palette.SmallBold,
            AutoSize = true,
            Location = new Point(x, y)
        });
    }

    void ConfigureText(TextBox box, string value, int x, int y, int width)
    {
        box.Text = value;
        box.Font = Palette.Body;
        box.BackColor = Palette.Panel;
        box.ForeColor = Palette.Ink;
        box.BorderStyle = BorderStyle.FixedSingle;
        box.Bounds = new Rectangle(x, y, width, 38);
        Controls.Add(box);
    }

    void ConfigureNumber(NumericUpDown control, int value, int x, int y)
    {
        control.Minimum = 1;
        control.Maximum = 100;
        control.Value = Math.Clamp(value, 1, 100);
        control.Font = Palette.Body;
        control.BackColor = Palette.Panel;
        control.ForeColor = Palette.Cyan;
        control.Bounds = new Rectangle(x, y, 250, 38);
        Controls.Add(control);
    }

    Button MakeButton(string text, Color color, int x)
    {
        return new Button
        {
            Text = text,
            Bounds = new Rectangle(x, 455, 150, 42),
            FlatStyle = FlatStyle.Flat,
            BackColor = Palette.Panel,
            ForeColor = color,
            Font = Palette.BodyBold,
            DialogResult = DialogResult.None
        };
    }

    void SaveAndClose()
    {
        if (string.IsNullOrWhiteSpace(_company.Text) || string.IsNullOrWhiteSpace(_venue.Text))
        {
            MessageBox.Show(this, "Completa el nombre de la empresa y del establecimiento.",
                "Datos requeridos", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        Settings = Settings with
        {
            CompanyName = _company.Text.Trim(),
            VenueName = _venue.Text.Trim(),
            AudioCreditCost = (int)_audioCost.Value,
            VideoCreditCost = (int)_videoCost.Value
        };
        DialogResult = DialogResult.OK;
        Close();
    }
}
