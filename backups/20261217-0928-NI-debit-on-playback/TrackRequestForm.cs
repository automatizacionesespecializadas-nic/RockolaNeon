using RockolaNeon.Ui;

namespace RockolaNeon;

sealed class TrackRequestForm : Form
{
    readonly Button _normalButton = new();
    readonly Button _vipButton = new();

    public bool IsVip { get; private set; }

    public TrackRequestForm(string trackTitle, string artist, string mediaLabel,
        int balance, int normalCost, int vipCost)
    {
        var canNormal = balance >= normalCost;
        var canVip = balance >= vipCost;

        Text = "CONFIRMAR REPRODUCCIÓN";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ShowIcon = false;
        KeyPreview = true;
        BackColor = Palette.Bg;
        ForeColor = Palette.Ink;
        Font = Palette.Body;
        ClientSize = new Size(720, 340);

        Controls.Add(new Label
        {
            Text = "CANCIÓN SELECCIONADA",
            ForeColor = Palette.Cyan,
            Font = Palette.FontOf("Bahnschrift", 17, FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleCenter,
            AutoSize = false,
            Bounds = new Rectangle(30, 24, 660, 34)
        });
        Controls.Add(new Label
        {
            Text = trackTitle,
            ForeColor = Palette.Ink,
            Font = Palette.FontOf("Bahnschrift", 23, FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleCenter,
            AutoEllipsis = true,
            AutoSize = false,
            Bounds = new Rectangle(34, 70, 652, 52)
        });
        Controls.Add(new Label
        {
            Text = $"{artist}   ·   {mediaLabel}",
            ForeColor = Palette.Muted,
            Font = Palette.Body,
            TextAlign = ContentAlignment.MiddleCenter,
            AutoEllipsis = true,
            AutoSize = false,
            Bounds = new Rectangle(34, 124, 652, 30)
        });
        Controls.Add(new Label
        {
            Text = $"CRÉDITOS DISPONIBLES: {balance:N0}",
            ForeColor = Palette.Green,
            Font = Palette.BodyBold,
            TextAlign = ContentAlignment.MiddleCenter,
            AutoSize = false,
            Bounds = new Rectangle(34, 164, 652, 28)
        });

        var buttonWidth = canNormal && canVip ? 300 : 420;
        var left = (ClientSize.Width - buttonWidth) / 2;
        if (canNormal)
        {
            ConfigureChoiceButton(_normalButton, $"REPRODUCIR NORMAL\n{normalCost} CRÉDITO(S)",
                Palette.Cyan, new Rectangle(left, 220, buttonWidth, 76), 0);
            _normalButton.Click += (_, _) => Confirm(false);
            Controls.Add(_normalButton);
        }

        if (canVip)
        {
            var vipLeft = canNormal ? left + buttonWidth + 18 : left;
            ConfigureChoiceButton(_vipButton, $"REPRODUCCIÓN VIP\n{vipCost} CRÉDITO(S)",
                Palette.Magenta, new Rectangle(vipLeft, 220, buttonWidth, 76), 1);
            _vipButton.Click += (_, _) => Confirm(true);
            Controls.Add(_vipButton);
        }

        AcceptButton = canNormal ? _normalButton : _vipButton;
        CancelButton = null;
        if (canNormal)
            _normalButton.TabIndex = 0;
        if (canVip)
            _vipButton.TabIndex = canNormal ? 1 : 0;

        Shown += (_, _) =>
        {
            if (canNormal)
                _normalButton.Focus();
            else if (canVip)
                _vipButton.Focus();
        };
        KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Escape)
            {
                DialogResult = DialogResult.Cancel;
                Close();
                e.Handled = true;
            }
        };
    }

    static void ConfigureChoiceButton(Button button, string text, Color accent,
        Rectangle bounds, int tabIndex)
    {
        button.Text = text;
        button.Bounds = bounds;
        button.TabIndex = tabIndex;
        button.FlatStyle = FlatStyle.Flat;
        button.FlatAppearance.BorderColor = accent;
        button.FlatAppearance.BorderSize = 2;
        button.FlatAppearance.MouseOverBackColor = Color.FromArgb(48, accent);
        button.BackColor = Palette.Panel;
        button.ForeColor = accent;
        button.Font = Palette.FontOf("Bahnschrift", 15, FontStyle.Bold);
        button.TextAlign = ContentAlignment.MiddleCenter;
        button.UseVisualStyleBackColor = false;
    }

    void Confirm(bool vip)
    {
        IsVip = vip;
        DialogResult = DialogResult.OK;
        Close();
    }
}
