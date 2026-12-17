using RockolaNeon.Models;

namespace RockolaNeon.Ui;

sealed class TrackListControl : NeonControl
{
    const int RowHeight = 62;

    Track[] _tracks = [];
    int _scroll;
    int _hover = -1;

    [System.ComponentModel.Browsable(false)]
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Album? Album { get; set; }
    [System.ComponentModel.Browsable(false)]
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public int SelectedIndex { get; set; }
    [System.ComponentModel.Browsable(false)]
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Track? NowPlaying { get; set; }
    [System.ComponentModel.Browsable(false)]
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Func<Track, bool>? IsQueued { get; set; }
    [System.ComponentModel.Browsable(false)]
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public bool ZoneActive { get; set; }
    [System.ComponentModel.Browsable(false)]
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public float Phase { get; set; }

    public event EventHandler<int>? ItemClicked;
    public event EventHandler<int>? ItemDoubleClicked;
    public event EventHandler<int>? WheelStep;

    static void DrawFittedText(Graphics graphics, string text, Font baseFont, Brush brush, RectangleF bounds, StringAlignment alignment = StringAlignment.Near)
    {
        if (string.IsNullOrWhiteSpace(text) || bounds.Width <= 1 || bounds.Height <= 1)
            return;

        using var format = new StringFormat
        {
            Alignment = alignment,
            LineAlignment = StringAlignment.Center,
            Trimming = StringTrimming.None
        };

        for (var size = baseFont.Size; size >= 6.5f; size -= 0.5f)
        {
            using var font = Palette.FontOf(baseFont.FontFamily.Name, size, baseFont.Style);
            var measured = graphics.MeasureString(text, font, new SizeF(bounds.Width, bounds.Height), format);
            if (measured.Width <= bounds.Width + 1 && measured.Height <= bounds.Height + 1)
            {
                graphics.DrawString(text, font, brush, bounds, format);
                return;
            }
        }

        using var minimum = Palette.FontOf(baseFont.FontFamily.Name, 6.5f, baseFont.Style);
        graphics.DrawString(text, minimum, brush, bounds, format);
    }

    public void SetTracks(IReadOnlyList<Track> tracks)
    {
        _tracks = tracks.ToArray();
        _scroll = 0;
        EnsureVisible();
        Invalidate();
    }

    public void EnsureVisible()
    {
        if (_tracks.Length == 0)
        {
            _scroll = 0;
            return;
        }

        var rows = VisibleRows();
        if (SelectedIndex < _scroll)
            _scroll = SelectedIndex;
        if (SelectedIndex >= _scroll + rows)
            _scroll = SelectedIndex - rows + 1;
        _scroll = Math.Clamp(_scroll, 0, Math.Max(0, _tracks.Length - rows));
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        var hit = HitTest(e.Location);
        if (hit == _hover)
            return;
        _hover = hit;
        Cursor = hit >= 0 ? Cursors.Hand : Cursors.Default;
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _hover = -1;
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
        var accent = Palette.Cycle(Phase + 1.6f);
        var frame = new RectangleF(1, 1, Math.Max(1, Width - 3), Math.Max(1, Height - 3));
        Palette.FillRound(graphics, frame, 22, Palette.Panel);
        // El marco del listado conserva su neón visible incluso cuando el foco está en álbumes.
        Palette.GlowRound(graphics, RectangleF.Inflate(frame, -1, -1), 22, accent, 0.75f + 0.25f * MathF.Sin(Phase), true);

        using var titleBrush = new SolidBrush(Palette.Ink);
        using var muted = new SolidBrush(Palette.Muted);
        using var cyan = new SolidBrush(Palette.Cyan);
        var header = new RectangleF(22, 16, Width - 44, 62);
        if (Album == null)
        {
            graphics.DrawString("Sin álbum", Palette.Title, titleBrush, header);
        }
        else
        {
            DrawFittedText(graphics, Album.Title, Palette.Title, titleBrush, new RectangleF(header.X, header.Y, header.Width, 26));
            DrawFittedText(graphics, $"{Album.Artist}   ·   {_tracks.Length} PISTAS", Palette.Body, cyan, new RectangleF(header.X, header.Y + 28, header.Width, 22));
        }

        using var line = new Pen(Color.FromArgb(40, Palette.Cyan), 1f);
        graphics.DrawLine(line, 22, 84, Width - 22, 84);

        if (_tracks.Length == 0)
        {
            graphics.DrawString("Este álbum no tiene pistas", Palette.Body, muted, new RectangleF(0, 100, Width, Height - 150), Palette.Center);
        }
        else
        {
            var rows = VisibleRows();
            for (var row = 0; row < rows; row++)
            {
                var index = _scroll + row;
                if (index >= _tracks.Length)
                    break;
                DrawRow(graphics, _tracks[index], index, RowRect(row));
            }

            DrawThumb(graphics);
        }

        graphics.DrawString("↑ ↓ ELEGIR PISTA   ENTER / DOBLE CLIC: AÑADIR A COLA   +: CRÉDITO", Palette.Small, muted, new RectangleF(12, Height - 30, Width - 24, 20), Palette.Center);
    }

    void DrawRow(Graphics graphics, Track track, int index, RectangleF bounds)
    {
        var selected = index == SelectedIndex;
        var playing = NowPlaying != null && ReferenceEquals(NowPlaying, track);
        var accent = Palette.Cycle(Phase + index * 0.2f);
        if (selected)
        {
            Palette.FillRound(graphics, RectangleF.Inflate(bounds, -8, -4), 10, Color.FromArgb(46, accent));
            Palette.GlowRound(graphics, RectangleF.Inflate(bounds, -8, -4), 10, accent, 0.65f + 0.35f * MathF.Sin(Phase), true);
        }
        else if (index == _hover)
        {
            Palette.FillRound(graphics, RectangleF.Inflate(bounds, -8, -4), 10, Color.FromArgb(24, 255, 255, 255));
        }

        using var bar = new SolidBrush(playing ? Palette.Green : selected ? accent : Color.FromArgb(50, Palette.Muted));
        graphics.FillRectangle(bar, bounds.X + 16, bounds.Y + 14, 3, bounds.Height - 28);

        using var numberBrush = new SolidBrush(selected ? Palette.Magenta : Palette.Muted);
        using var nameBrush = new SolidBrush(playing ? Palette.Green : Palette.Ink);
        using var timeBrush = new SolidBrush(Palette.Muted);
        var number = new RectangleF(bounds.X + 28, bounds.Y, 42, bounds.Height);
        graphics.DrawString(track.Number.ToString("00"), Palette.Mono, numberBrush, number, Palette.Center);
        var mediaBadge = new RectangleF(bounds.X + 74, bounds.Y + 18, 54, 24);
        var mediaColor = track.IsVideo ? Palette.Magenta : Palette.Cyan;
        Palette.FillRound(graphics, mediaBadge, 8, Color.FromArgb(38, mediaColor));
        using (var mediaBrush = new SolidBrush(mediaColor))
            graphics.DrawString(track.MediaLabel, Palette.SmallBold, mediaBrush, mediaBadge, Palette.Center);

        var queued = IsQueued?.Invoke(track) == true;
        var titleX = mediaBadge.Right + 8;
        var titleWidth = Math.Max(0, bounds.Right - titleX - (queued ? 196 : 130));
        DrawFittedText(graphics, track.Title, selected ? Palette.TrackBold : Palette.Track, nameBrush,
            new RectangleF(titleX, bounds.Y + 4, titleWidth, bounds.Height - 8));
        if (queued)
        {
            var badge = new RectangleF(bounds.Right - 168, bounds.Y + 18, 62, 24);
            Palette.FillRound(graphics, badge, 8, Color.FromArgb(40, Palette.Green));
            using var badgeBrush = new SolidBrush(Palette.Green);
            graphics.DrawString("COLA", Palette.SmallBold, badgeBrush, badge, Palette.Center);
        }

        graphics.DrawString(track.Clock, Palette.Mono, timeBrush, new RectangleF(bounds.Right - 96, bounds.Y, 70, bounds.Height), Palette.Center);
    }

    void DrawThumb(Graphics graphics)
    {
        var rows = VisibleRows();
        if (_tracks.Length <= rows)
            return;
        var track = new RectangleF(Width - 14, 96, 4, Height - 136);
        using var groove = new SolidBrush(Color.FromArgb(40, Palette.Muted));
        graphics.FillRectangle(groove, track);
        var thumbH = Math.Max(28f, track.Height * rows / _tracks.Length);
        var span = Math.Max(1, _tracks.Length - rows);
        var y = track.Y + (track.Height - thumbH) * _scroll / span;
        using var thumb = new SolidBrush(Palette.Cycle(Phase));
        graphics.FillRectangle(thumb, track.X, y, track.Width, thumbH);
    }

    RectangleF RowRect(int visibleRow)
    {
        return new RectangleF(8, 92 + visibleRow * RowHeight, Width - 16, RowHeight);
    }

    int VisibleRows()
    {
        var height = Math.Max(RowHeight, Height - 128);
        return Math.Max(1, height / RowHeight);
    }

    int HitTest(Point location)
    {
        var rows = VisibleRows();
        for (var row = 0; row < rows; row++)
        {
            var index = _scroll + row;
            if (index >= _tracks.Length)
                break;
            if (RowRect(row).Contains(location))
                return index;
        }

        return -1;
    }
}
