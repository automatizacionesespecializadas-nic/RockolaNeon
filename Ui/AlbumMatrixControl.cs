using RockolaNeon.Models;

namespace RockolaNeon.Ui;

sealed class AlbumMatrixControl : NeonControl
{
    Album[] _albums = [];
    int _selectedIndex = -1;
    int[]? _randomDisplayIndices;
    [System.ComponentModel.Browsable(false)]
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public int SelectedIndex
    {
        get => _selectedIndex;
        set { if (_selectedIndex == value) return; _selectedIndex = value; Invalidate(); }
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
    public bool ZoneActive { get; set; } = true;
    [System.ComponentModel.Browsable(false)]
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public float Phase { get; set; }
    public int HoverIndex { get; private set; } = -1;

    public event EventHandler<int>? ItemClicked;
    public event EventHandler<int>? ItemDoubleClicked;
    public event EventHandler<int>? WheelStep;

    public int Page => SelectedIndex < 0 ? 0 : SelectedIndex / 4;
    public int PageCount => Math.Max(1, (_albums.Length + 3) / 4);

    public void SetAlbums(IReadOnlyList<Album> albums)
    {
        if (_albums.Length == albums.Count && _albums.SequenceEqual(albums)) return;
        _albums = albums.ToArray();
        _randomDisplayIndices = null;
        Invalidate();
    }

    public void SetRandomDisplayIndices(IReadOnlyList<int> indices)
    {
        var next = indices.Where(index => index >= 0 && index < _albums.Length)
            .Distinct().Take(4).ToArray();
        if (_randomDisplayIndices != null && _randomDisplayIndices.SequenceEqual(next))
            return;
        _randomDisplayIndices = next;
        Invalidate();
    }

    public void UseCatalogOrder()
    {
        if (_randomDisplayIndices == null)
            return;
        _randomDisplayIndices = null;
        Invalidate();
    }

    public bool TryGetRandomDisplayNeighbor(int selectedIndex, int delta, out int neighborIndex)
    {
        neighborIndex = selectedIndex;
        if (_randomDisplayIndices == null || _randomDisplayIndices.Length == 0 || delta == 0)
            return false;

        var slot = Array.IndexOf(_randomDisplayIndices, selectedIndex);
        if (slot < 0)
            return false;

        var step = Math.Sign(delta);
        var nextSlot = (slot + step + _randomDisplayIndices.Length) % _randomDisplayIndices.Length;
        neighborIndex = _randomDisplayIndices[nextSlot];
        return true;
    }

    int DisplayIndexAt(int slot) =>
        _randomDisplayIndices != null
            ? (slot < _randomDisplayIndices.Length ? _randomDisplayIndices[slot] : -1)
            : Page * 4 + slot;

    public int HitTest(Point location)
    {
        for (var slot = 0; slot < 4; slot++)
        {
            var index = DisplayIndexAt(slot);
            if (index < 0 || index >= _albums.Length)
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

    protected override void OnPaint(PaintEventArgs e)
    {
        var graphics = e.Graphics;
        Palette.Prepare(graphics);
        graphics.Clear(Palette.Bg);

        var accent = Palette.Cycle(Phase);
        var frame = new RectangleF(1, 1, Math.Max(1, Width - 3), Math.Max(1, Height - 3));
        Palette.FillRound(graphics, frame, 22, Palette.Panel);
        // El marco exterior del contenedor de álbumes permanece encendido aunque el foco esté en las pistas.
        Palette.GlowRound(graphics, RectangleF.Inflate(frame, -1, -1), 22, accent, 0.55f + 0.45f * MathF.Sin(Phase), true);
        DrawNeonLabel(graphics, CompanyName, 26f, Palette.Cyan,
            new RectangleF(14, 8, Width - 28, 46));
        DrawNeonLabel(graphics, VenueName, 15f, Palette.Magenta,
            new RectangleF(18, 54, Width * 0.55f - 18, 28));
        DrawNeonLabel(graphics, $"CRÉDITOS DISPONIBLES: {Credits:N0}", 15f, Palette.Green,
            new RectangleF(Width * 0.55f, 54, Width * 0.45f - 18, 28));
        if (_albums.Length == 0)
        {
            using var brush = new SolidBrush(Palette.Muted);
            graphics.DrawString("Ningún álbum con esta letra", Palette.Title, brush, ClientRectangle, Palette.Center);
            return;
        }

        for (var slot = 0; slot < 4; slot++)
        {
            var index = DisplayIndexAt(slot);
            var rect = CardRect(slot);
            if (index < 0 || index >= _albums.Length)
            {
                Palette.FillRound(graphics, rect, 16, Color.FromArgb(255, 10, 8, 16));
                continue;
            }

            DrawCard(graphics, _albums[index], rect, index == SelectedIndex, index == HoverIndex);
        }

        using var muted = new SolidBrush(Palette.Muted);
        if (_randomDisplayIndices == null)
            graphics.DrawString($"PÁGINA  {Page + 1}  /  {PageCount}", Palette.SmallBold, muted,
                new RectangleF(16, Height - 58, Width - 32, 18), Palette.Center);
        graphics.DrawString("↑ ↓ ← → ÁLBUMES      MANTENER ← / →  A–Z      ENTER / TAB  PISTAS", Palette.Small, muted, new RectangleF(12, Height - 34, Width - 24, 22), Palette.Center);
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
        // Solo dejamos artista y metadatos debajo de la portada; el título ya está en la imagen.
        var textHeight = Math.Max(42f, bounds.Height * 0.16f);
        var coverSize = Math.Max(1f, Math.Min(bounds.Width - pad * 2, bounds.Height - textHeight - pad * 1.2f));
        var cover = new RectangleF(bounds.X + (bounds.Width - coverSize) / 2f, bounds.Y + pad * 0.85f, coverSize, coverSize);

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

        var text = new RectangleF(bounds.X + pad, cover.Bottom + 8, bounds.Width - pad * 2, bounds.Bottom - cover.Bottom - pad);
        using var artistBrush = new SolidBrush(selected ? Palette.Cyan : Palette.Muted);
        using var metaBrush = new SolidBrush(Palette.Muted);
        const float artistHeight = 26f;
        DrawFittedLabel(graphics, album.Artist, Palette.Body, artistBrush,
            new RectangleF(text.X, text.Y, text.Width, artistHeight));
        var metaY = text.Y + artistHeight;
        var metaHeight = Math.Max(14f, text.Bottom - metaY);
        graphics.DrawString(album.Subtitle, Palette.Small, metaBrush,
            new RectangleF(text.X, metaY, text.Width, metaHeight), Palette.Ellipsis);
    }

    RectangleF CardRect(int slot)
    {
        const float header = 82f;
        const float footer = 62f;
        var gap = Math.Max(8f, Width * 0.010f);
        var grid = new RectangleF(gap, header, Width - gap * 2, Height - footer - header);
        var cardW = (grid.Width - gap) / 2f;
        var cardH = (grid.Height - gap) / 2f;
        var col = slot % 2;
        var row = slot / 2;
        return new RectangleF(grid.X + col * (cardW + gap), grid.Y + row * (cardH + gap), cardW, cardH);
    }
}
