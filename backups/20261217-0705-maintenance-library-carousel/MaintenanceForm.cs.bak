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
        ClientSize = new Size(820, 650);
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
            Bounds = new Rectangle(30, 20, 760, 48)
        };
        Controls.Add(heading);

        AddLabel("Nombre de la empresa / operador", 48, 90);
        ConfigureText(_company, settings.CompanyName, 48, 118, 724);
        AddLabel("Nombre del establecimiento", 48, 172);
        ConfigureText(_venue, settings.VenueName, 48, 200, 724);

        AddLabel("COLA NORMAL · AUDIO", 48, 265);
        ConfigureNumber(_normalAudioCost, settings.NormalAudioCreditCost, 48, 293);
        AddLabel("COLA NORMAL · VIDEO / KARAOKE", 430, 265);
        ConfigureNumber(_normalVideoCost, settings.NormalVideoCreditCost, 430, 293);

        AddLabel("VIP / PREMIUM · AUDIO", 48, 355);
        ConfigureNumber(_vipAudioCost, settings.VipAudioCreditCost, 48, 383);
        AddLabel("VIP / PREMIUM · VIDEO / KARAOKE", 430, 355);
        ConfigureNumber(_vipVideoCost, settings.VipVideoCreditCost, 430, 383);

        var credits = new Label
        {
            Text = $"Saldo actual de créditos: {settings.Credits:N0}",
            ForeColor = Palette.Green,
            Font = Palette.BodyBold,
            AutoSize = false,
            Bounds = new Rectangle(48, 450, 724, 30)
        };
        Controls.Add(credits);

        var database = new Label
        {
            Text = $"Base de datos: {databasePath}",
            ForeColor = Palette.Muted,
            Font = Palette.Small,
            AutoEllipsis = true,
            AutoSize = false,
            Bounds = new Rectangle(48, 488, 724, 28)
        };
        Controls.Add(database);

        var save = MakeButton("GUARDAR", Palette.Green, 470);
        save.Click += (_, _) => SaveAndClose();
        var cancel = MakeButton("CANCELAR", Palette.Magenta, 630);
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
            Bounds = new Rectangle(x, 570, 150, 42),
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
            NormalAudioCreditCost = (int)_normalAudioCost.Value,
            NormalVideoCreditCost = (int)_normalVideoCost.Value,
            VipAudioCreditCost = (int)_vipAudioCost.Value,
            VipVideoCreditCost = (int)_vipVideoCost.Value
        };
        DialogResult = DialogResult.OK;
        Close();
    }
}
