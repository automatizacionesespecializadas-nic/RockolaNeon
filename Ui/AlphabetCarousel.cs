namespace RockolaNeon.Ui;

sealed class AlphabetCarousel : NeonControl
{
    [System.ComponentModel.Browsable(false)]
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public string Letters { get; set; } = "*ABCDEFGHIJKLMNOPQRSTUVWXYZ#";
    [System.ComponentModel.Browsable(false)]
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public int Index { get; set; }
    [System.ComponentModel.Browsable(false)]
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public string Caption { get; set; } = "ARTISTAS";
    [System.ComponentModel.Browsable(false)]
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public int Matches { get; set; }
    [System.ComponentModel.Browsable(false)]
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public float Phase { get; set; }

    protected override void OnPaint(PaintEventArgs e)
    {
        var graphics = e.Graphics;
        Palette.Prepare(graphics);
        graphics.Clear(Color.FromArgb(245, 8, 6, 16));
        var accent = Palette.Cycle(Phase);
        var frame = new RectangleF(2, 2, Math.Max(1, Width - 6), Math.Max(1, Height - 6));
        Palette.FillRound(graphics, frame, 24, Color.FromArgb(255, 10, 8, 18));
        Palette.GlowRound(graphics, frame, 24, accent, 0.7f + 0.3f * MathF.Sin(Phase), true);

        using var muted = new SolidBrush(Palette.Muted);
        using var ink = new SolidBrush(Palette.Ink);
        graphics.DrawString("BUSCADOR", Palette.SmallBold, muted, new RectangleF(0, 14, Width, 18), Palette.Center);

        var selected = Math.Clamp(Index, 0, Letters.Length - 1);
        var center = Width / 2f;
        const float spacing = 52f;
        for (var i = 0; i < Letters.Length; i++)
        {
            var x = center + (i - selected) * spacing;
            if (x < 36 || x > Width - 36)
                continue;
            var distance = Math.Abs(i - selected);
            var glyph = Glyph(Letters[i], distance == 0);
            var font = distance == 0
                ? glyph.Length > 1 ? Palette.NowTitle : Palette.Letter
                : Palette.LetterSmall;
            var color = distance == 0 ? accent : Color.FromArgb(Math.Max(40, 170 - distance * 24), Palette.Ink);
            var size = graphics.MeasureString(glyph, font);
            if (distance == 0)
            {
                var halo = new RectangleF(x - 46, 58, 92, 78);
                Palette.FillRound(graphics, halo, 16, Color.FromArgb(36, accent));
            }

            using var brush = new SolidBrush(color);
            graphics.DrawString(glyph, font, brush, x - size.Width / 2f, distance == 0 ? 62 : 84);
        }

        var letter = Letters[selected];
        var subject = letter == '*' ? "TODO EL CATÁLOGO" : $"{Caption}  ·  {Glyph(letter, true)}";
        graphics.DrawString(subject, Palette.Title, ink, new RectangleF(0, Height - 62, Width, 26), Palette.Center);
        graphics.DrawString($"{Matches} COINCIDENCIAS     ·     SE OCULTA EN 2 s", Palette.Small, muted, new RectangleF(0, Height - 34, Width, 20), Palette.Center);
    }

    static string Glyph(char letter, bool selected) => letter switch
    {
        '*' => selected ? "TODO" : "*",
        '#' => "#",
        _ => letter.ToString()
    };
}
