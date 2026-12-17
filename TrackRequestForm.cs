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
        ClientSize = new Size(720, 380);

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

        const int buttonWidth = 300;
        const int buttonGap = 18;
        var choicesWidth = (canNormal && canVip) ? buttonWidth * 2 + buttonGap : 420;
        var choicesLeft = (ClientSize.Width - choicesWidth) / 2;
        var singleButtonWidth = 420;
        if (canNormal)
        {
            var normalWidth = canVip ? buttonWidth : singleButtonWidth;
            var normalLeft = canVip ? choicesLeft : (ClientSize.Width - singleButtonWidth) / 2;
            ConfigureChoiceButton(_normalButton, $"REPRODUCIR NORMAL\n{normalCost} CRÉDITO(S)",
                Palette.Cyan, new Rectangle(normalLeft, 220, normalWidth, 76), 0);
            _normalButton.Click += (_, _) => Confirm(false);
            Controls.Add(_normalButton);
        }

        if (canVip)
        {
            var vipWidth = canNormal ? buttonWidth : singleButtonWidth;
            var vipLeft = canNormal ? choicesLeft + buttonWidth + buttonGap : (ClientSize.Width - singleButtonWidth) / 2;
            ConfigureChoiceButton(_vipButton, $"REPRODUCCIÓN VIP\n{vipCost} CRÉDITO(S)",
                Palette.Magenta, new Rectangle(vipLeft, 220, vipWidth, 76), 1);
            _vipButton.Click += (_, _) => Confirm(true);
            Controls.Add(_vipButton);
        }

        var cancelButton = new Button();
        ConfigureChoiceButton(cancelButton, "CANCELAR", Palette.Muted,
            new Rectangle((ClientSize.Width - 240) / 2, 310, 240, 52), 2);
        cancelButton.Click += (_, _) =>
        {
            DialogResult = DialogResult.Cancel;
            Close();
        };
        Controls.Add(cancelButton);

        AcceptButton = canNormal ? _normalButton : _vipButton;
        CancelButton = cancelButton;
        if (canNormal)
            _normalButton.TabIndex = 0;
        if (canVip)
            _vipButton.TabIndex = canNormal ? 1 : 0;
        cancelButton.TabIndex = canNormal || canVip ? 2 : 0;

        Shown += (_, _) =>
        {
            if (canNormal)
                _normalButton.Focus();
            else if (canVip)
                _vipButton.Focus();
            else
                cancelButton.Focus();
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
