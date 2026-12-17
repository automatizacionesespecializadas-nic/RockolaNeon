using RockolaNeon.Models;

namespace RockolaNeon.Ui;

sealed class AlbumCarouselControl : NeonControl
{
    Album[] _albums = [];
    int _selectedIndex = -1;
    [System.ComponentModel.Browsable(false)]
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public int SelectedIndex
    {
        get => _selectedIndex;
        set
        {
            var next = _albums.Length == 0 ? -1 : Math.Clamp(value, 0, _albums.Length - 1);
            if (_selectedIndex == next) return;
            _selectedIndex = next; Invalidate();
        }
    }
    [System.ComponentModel.Browsable(false)]
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public string CompanyName { get; set; } = "ROCKONOLAS UMAÑA";
    [System.ComponentModel.Browsable(false)]
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public string VenueName { get; set; } = "BAR: EL MARTIRIO";
    [System.ComponentModel.Browsable(false)]
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public int Credits { get; set; }
    [System.ComponentModel.Browsable(false)]
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public float Phase { get; set; }
    public event EventHandler<int>? AlbumSelected;

    public void SetAlbums(IReadOnlyList<Album> albums)
    {
        if (_albums.Length == albums.Count && _albums.SequenceEqual(albums)) return;
        _albums = albums.ToArray();
        _selectedIndex = _albums.Length == 0 ? -1 : Math.Clamp(_selectedIndex, 0, _albums.Length - 1);
        Invalidate();
    }

    IEnumerable<int> VisibleOffsets()
    {
        if (_albums.Length <= 1)
        {
            yield return 0;
            yield break;
        }

        var extent = Math.Min(2, _albums.Length / 2);
        for (var offset = -extent; offset <= extent; offset++)
            yield return offset;
    }

    int AlbumIndexAtOffset(int offset)
    {
        var selected = Math.Clamp(SelectedIndex, 0, _albums.Length - 1);
        return (selected + offset % _albums.Length + _albums.Length) % _albums.Length;
    }

    static void DrawNeonLabel(Graphics graphics, string text, float fontSize, Color color, RectangleF bounds)
    {
        if (string.IsNullOrWhiteSpace(text) || bounds.Width <= 1 || bounds.Height <= 1)
            return;

        using var format = new StringFormat
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center,
            Trimming = StringTrimming.None,
            FormatFlags = StringFormatFlags.NoWrap
        };

        Font? fitted = null;
        for (var size = fontSize; size >= 13f; size -= 0.5f)
        {
            var candidate = Palette.FontOf("Bahnschrift", size, FontStyle.Bold);
            var measured = graphics.MeasureString(text, candidate, new SizeF(bounds.Width - 12, bounds.Height), format);
            if (measured.Width <= bounds.Width - 12 && measured.Height <= bounds.Height)
            {
                fitted = candidate;
                break;
            }
            candidate.Dispose();
        }

        fitted ??= Palette.FontOf("Bahnschrift", 13f, FontStyle.Bold);
        using (fitted)
        {
            using (var glow = new SolidBrush(Color.FromArgb(78, color)))
            {
                foreach (var (x, y) in new[] { (-2f, 0f), (2f, 0f), (0f, -2f), (0f, 2f), (-1f, -1f), (1f, 1f) })
                    graphics.DrawString(text, fitted, glow, new RectangleF(bounds.X + x, bounds.Y + y, bounds.Width, bounds.Height), format);
            }
            using var core = new SolidBrush(color);
            graphics.DrawString(text, fitted, core, bounds, format);
        }
    }

    static void DrawFittedText(Graphics graphics, string text, Font baseFont, Brush brush, RectangleF bounds)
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

        for (var size = baseFont.Size; size >= 5.5f; size -= 0.5f)
        {
            using var font = Palette.FontOf(baseFont.FontFamily.Name, size, baseFont.Style);
            var measured = graphics.MeasureString(text, font, new SizeF(bounds.Width, bounds.Height), format);
            if (measured.Height <= bounds.Height + 1)
            {
                graphics.DrawString(text, font, brush, bounds, format);
                return;
            }
        }

        using var minimum = Palette.FontOf(baseFont.FontFamily.Name, 5.5f, baseFont.Style);
        graphics.DrawString(text, minimum, brush, bounds, format);
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        var hit = HitTest(e.Location);
        if (hit >= 0)
            AlbumSelected?.Invoke(this, hit);
    }

    int HitTest(Point point)
    {
        if (_albums.Length == 0) return -1;
        const float contentTop = 98f;
        const float contentBottom = 100f;
        var contentHeight = Math.Max(1f, Height - contentTop - contentBottom);
        var center = ClientSize.Width / 2f;
        var cardW = Math.Min(Width * 0.34f, contentHeight * 0.78f);
        var cardH = Math.Min(contentHeight * 0.78f, cardW * 1.15f);
        var gap = cardW * 0.16f;
        foreach (var offset in VisibleOffsets())
        {
            var index = AlbumIndexAtOffset(offset);
            var scale = offset == 0 ? 1f : 0.78f;
            var w = cardW * scale;
            var h = cardH * scale;
            var x = center + offset * (cardW * 0.72f + gap) - w / 2f;
            var y = contentTop + (contentHeight - h) / 2f - (offset == 0 ? 8 : 0);
            if (new RectangleF(x, y, w, h).Contains(point)) return index;
        }
        return -1;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Palette.Prepare(g);
        g.Clear(Palette.Bg);
        var frame = new RectangleF(1, 1, Math.Max(1, Width - 3), Math.Max(1, Height - 3));
        Palette.FillRound(g, frame, 22, Palette.Panel);
        Palette.GlowRound(g, RectangleF.Inflate(frame, -1, -1), 22, Palette.Cycle(Phase), 0.6f + 0.4f * MathF.Sin(Phase), true);
        DrawNeonLabel(g, CompanyName, 26f, Palette.Cyan,
            new RectangleF(14, 8, Width - 28, 46));
        DrawNeonLabel(g, VenueName, 15f, Palette.Magenta,
            new RectangleF(18, 54, Width * 0.55f - 18, 28));
        DrawNeonLabel(g, $"CRÉDITOS DISPONIBLES: {Credits:N0}", 15f, Palette.Green,
            new RectangleF(Width * 0.55f, 54, Width * 0.45f - 18, 28));

        if (_albums.Length == 0)
        {
            using var empty = new SolidBrush(Palette.Muted);
            g.DrawString("No hay álbumes para mostrar", Palette.Title, empty, ClientRectangle, Palette.Center);
            return;
        }

        const float contentTop = 98f;
        const float contentBottom = 100f;
        var contentHeight = Math.Max(1f, Height - contentTop - contentBottom);
        var center = Width / 2f;
        var cardW = Math.Min(Width * 0.34f, contentHeight * 0.78f);
        var cardH = Math.Min(contentHeight * 0.78f, cardW * 1.15f);
        var gap = cardW * 0.16f;

        foreach (var offset in VisibleOffsets())
        {
            var index = AlbumIndexAtOffset(offset);
            var selected = offset == 0;
            var scale = selected ? 1f : 0.78f;
            var w = cardW * scale;
            var h = cardH * scale;
            var x = center + offset * (cardW * 0.72f + gap) - w / 2f;
            var y = contentTop + (contentHeight - h) / 2f - (selected ? 8 : 0);
            var rect = new RectangleF(x, y, w, h);
            Palette.FillRound(g, rect, 18, selected ? Color.FromArgb(255, 25, 17, 40) : Palette.Card);
            if (selected)
                Palette.GlowRound(g, rect, 18, Palette.Cyan, 0.7f + 0.3f * MathF.Sin(Phase), true);

            var pad = Math.Max(8, w * 0.06f);
            var labelHeight = selected ? 48f : 40f;
            var coverSize = Math.Max(1, Math.Min(w - pad * 2 - 18, h - pad * 2 - labelHeight - 10));
            var cover = new RectangleF(x + (w - coverSize) / 2f, y + pad, coverSize, coverSize);
            using (var path = Palette.Round(cover, 12))
            {
                g.SetClip(path);
                var album = _albums[index];
                if (album.Cover != null) g.DrawImage(album.Cover, cover);
                else
                {
                    using var gradient = new LinearGradientBrush(cover, Palette.Purple, Palette.Cyan, 35f);
                    g.FillRectangle(gradient, cover);
                    using var initials = new SolidBrush(Palette.Ink);
                    g.DrawString(Palette.Initial(album.Title).ToString(), Palette.NowTitle, initials, cover, Palette.Center);
                }
                g.ResetClip();
            }

            using (var outline = Palette.Round(cover, 12))
            using (var pen = new Pen(Color.FromArgb(selected ? 220 : 90, selected ? Palette.Cyan : Palette.Magenta), selected ? 2.5f : 1f))
                g.DrawPath(pen, outline);

            using var title = new SolidBrush(Palette.Ink);
            using var artist = new SolidBrush(selected ? Palette.Cyan : Palette.Muted);
            var textY = cover.Bottom + 5;
            var titleHeight = selected ? 27f : 22f;
            DrawFittedText(g, _albums[index].Title, selected ? Palette.Title : Palette.BodyBold, title,
                new RectangleF(x + pad, textY, w - pad * 2, titleHeight));
            DrawFittedText(g, _albums[index].Artist, Palette.Small, artist,
                new RectangleF(x + pad, textY + titleHeight, w - pad * 2, labelHeight - titleHeight));
        }

        using var muted = new SolidBrush(Palette.Muted);
        g.DrawString($"{SelectedIndex + 1} / {_albums.Length}     ·     ← → ÁLBUMES     ·     ↑ ↓ CANCIONES     ·     MANTENER ← / → PARA BUSCAR A–Z",
            Palette.SmallBold, muted, new RectangleF(12, Height - 48, Width - 24, 22), Palette.Center);
    }
}