using RockolaNeon.Models;

namespace RockolaNeon.Ui;

sealed class AlbumMatrixControl : NeonControl
{
    Album[] _albums = [];
    public int SelectedIndex { get; set; } = -1;
    public string CompanyName { get; set; } = "ROCKONOLAS UMAÑA";
    public string VenueName { get; set; } = "BAR: EL MARTIRIO";
    public bool ZoneActive { get; set; } = true;
    public float Phase { get; set; }
    public int HoverIndex { get; private set; } = -1;

    public event EventHandler<int>? ItemClicked;
    public event EventHandler<int>? ItemDoubleClicked;
    public event EventHandler<int>? WheelStep;

    public int Page => SelectedIndex < 0 ? 0 : SelectedIndex / 4;
    public int PageCount => Math.Max(1, (_albums.Length + 3) / 4);

    public void SetAlbums(IReadOnlyList<Album> albums)
    {
        _albums = albums.ToArray();
        Invalidate();
    }

    public int HitTest(Point location)
    {
        for (var slot = 0; slot < 4; slot++)
        {
            var index = Page * 4 + slot;
            if (index >= _albums.Length)
                break;
            if (CardRect(slot).Contains(location))
                return index;
        }

        return -1;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        var hit = HitTest(e.Location);
        if (hit == HoverIndex)
            return;
        HoverIndex = hit;
        Cursor = hit >= 0 ? Cursors.Hand : Cursors.Default;
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        HoverIndex = -1;
        Cursor = Cursors.Default;
        Invalidate();
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        var hit = HitTest(e.Location);
        if (hit >= 0)
            ItemClicked?.Invoke(this, hit);
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        var hit = HitTest(e.Location);
        if (hit >= 0)
            ItemDoubleClicked?.Invoke(this, hit);
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        WheelStep?.Invoke(this, e.Delta > 0 ? -1 : 1);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var graphics = e.Graphics;
        Palette.Prepare(graphics);
        graphics.Clear(Palette.Bg);

        var accent = Palette.Cycle(Phase);
        var frame = new RectangleF(1, 1, Math.Max(1, Width - 3), Math.Max(1, Height - 3));
        Palette.FillRound(graphics, frame, 22, Palette.Panel);
        Palette.GlowRound(graphics, RectangleF.Inflate(frame, -1, -1), 22, ZoneActive ? accent : Palette.Purple, 0.55f + 0.45f * MathF.Sin(Phase), ZoneActive);
        using (var company = new SolidBrush(Palette.Ink))
            graphics.DrawString(CompanyName, Palette.Title, company, new RectangleF(16, 8, Width - 32, 26), Palette.Center);
        using (var venue = new SolidBrush(Palette.Cyan))
            graphics.DrawString(VenueName, Palette.SmallBold, venue, new RectangleF(12, Height - 82, Width - 24, 18), Palette.Center);

        if (_albums.Length == 0)
        {
            using var brush = new SolidBrush(Palette.Muted);
            graphics.DrawString("Ningún álbum con esta letra", Palette.Title, brush, ClientRectangle, Palette.Center);
            return;
        }

        for (var slot = 0; slot < 4; slot++)
        {
            var index = Page * 4 + slot;
            var rect = CardRect(slot);
            if (index >= _albums.Length)
            {
                Palette.FillRound(graphics, rect, 16, Color.FromArgb(255, 10, 8, 16));
                continue;
            }

            DrawCard(graphics, _albums[index], rect, index == SelectedIndex, index == HoverIndex);
        }

        using var muted = new SolidBrush(Palette.Muted);
        var pageText = $"PÁGINA  {Page + 1}  /  {PageCount}";
        graphics.DrawString(pageText, Palette.SmallBold, muted, new RectangleF(16, Height - 58, Width - 32, 18), Palette.Center);
        graphics.DrawString("↑ ↓ MOVER      ENTER / TAB  PISTAS      ← → A–Z      F1  VISTA", Palette.Small, muted, new RectangleF(12, Height - 34, Width - 24, 22), Palette.Center);
    }

    static void DrawFittedLabel(Graphics graphics, string text, Font baseFont, Brush brush, RectangleF bounds)
    {
        if (string.IsNullOrWhiteSpace(text) || bounds.Width <= 1 || bounds.Height <= 1)
            return;

        using var format = new StringFormat
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center,
            Trimming = StringTrimming.None,
            FormatFlags = StringFormatFlags.LineLimit
        };

        for (var size = baseFont.Size; size >= 6f; size -= 0.5f)
        {
            using var font = Palette.FontOf(baseFont.FontFamily.Name, size, baseFont.Style);
            var measured = graphics.MeasureString(text, font, new SizeF(bounds.Width, bounds.Height), format);
            if (measured.Height <= bounds.Height + 1)
            {
                graphics.DrawString(text, font, brush, bounds, format);
                return;
            }
        }

        using var minimum = Palette.FontOf(baseFont.FontFamily.Name, 6f, baseFont.Style);
        graphics.DrawString(text, minimum, brush, bounds, format);
    }

    void DrawCard(Graphics graphics, Album album, RectangleF bounds, bool selected, bool hover)
    {
        var glow = 0.55f + 0.45f * MathF.Sin(Phase);
        var accent = Palette.Cycle(Phase + album.Id * 0.35f);
        Palette.FillRound(graphics, bounds, 16, selected ? Color.FromArgb(255, 22, 16, 36) : Palette.Card);
        if (hover && !selected)
            Palette.FillRound(graphics, bounds, 16, Color.FromArgb(28, 255, 255, 255));
        Palette.GlowRound(graphics, bounds, 16, selected ? accent : Color.FromArgb(90, Palette.Cyan), glow, selected);
        if (selected)
            Palette.Corners(graphics, RectangleF.Inflate(bounds, -8, -8), accent, 18 + 6 * glow);

        var pad = Math.Max(12f, bounds.Width * 0.04f);
        var textHeight = Math.Max(84f, bounds.Height * 0.36f);
        var coverSize = Math.Max(1f, Math.Min(bounds.Width - pad * 2, bounds.Height - textHeight - pad * 1.4f));
        var cover = new RectangleF(bounds.X + (bounds.Width - coverSize) / 2f, bounds.Y + pad * 0.7f, coverSize, coverSize);

        using (var clip = Palette.Round(cover, 12))
        {
            graphics.SetClip(clip);
            if (album.Cover != null)
                graphics.DrawImage(album.Cover, cover);
            else
            {
                using var brush = new LinearGradientBrush(cover, Palette.Purple, Palette.Cyan, 40f);
                graphics.FillRectangle(brush, cover);
            }

            if (selected)
            {
                var y = cover.Top + (0.5f + 0.5f * MathF.Sin(Phase * 1.4f)) * cover.Height;
                using var scan = new Pen(Color.FromArgb(90, Palette.Cyan), 2f);
                graphics.DrawLine(scan, cover.Left, y, cover.Right, y);
            }

            graphics.ResetClip();
        }

        using (var rim = Palette.Round(cover, 12))
        using (var pen = new Pen(Color.FromArgb(selected ? 200 : 80, accent), selected ? 2f : 1f))
            graphics.DrawPath(pen, rim);

        var text = new RectangleF(bounds.X + pad, cover.Bottom + 6, bounds.Width - pad * 2, bounds.Bottom - cover.Bottom - pad);
        using var titleBrush = new SolidBrush(Palette.Ink);
        using var artistBrush = new SolidBrush(selected ? Palette.Cyan : Palette.Muted);
        using var metaBrush = new SolidBrush(Palette.Muted);
        const float titleHeight = 34f;
        const float artistHeight = 30f;
        DrawFittedLabel(graphics, album.Title, Palette.Title, titleBrush,
            new RectangleF(text.X, text.Y, text.Width, titleHeight));
        DrawFittedLabel(graphics, album.Artist, Palette.Body, artistBrush,
            new RectangleF(text.X, text.Y + titleHeight, text.Width, artistHeight));
        var metaY = text.Y + titleHeight + artistHeight;
        var metaHeight = Math.Max(14f, text.Bottom - metaY);
        graphics.DrawString(album.Subtitle, Palette.Small, metaBrush,
            new RectangleF(text.X, metaY, text.Width, metaHeight), Palette.Ellipsis);
    }

    RectangleF CardRect(int slot)
    {
        const float header = 42f;
        var footer = 100f;
        var gap = Math.Max(14f, Width * 0.018f);
        var grid = new RectangleF(gap, header, Width - gap * 2, Height - footer - header);
        var cardW = (grid.Width - gap) / 2f;
        var cardH = (grid.Height - gap) / 2f;
        var col = slot % 2;
        var row = slot / 2;
        return new RectangleF(grid.X + col * (cardW + gap), grid.Y + row * (cardH + gap), cardW, cardH);
    }
}
