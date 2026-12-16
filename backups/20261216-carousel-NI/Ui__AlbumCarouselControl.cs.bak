using RockolaNeon.Models;

namespace RockolaNeon.Ui;

sealed class AlbumCarouselControl : NeonControl
{
    Album[] _albums = [];
    public int SelectedIndex { get; set; } = -1;
    public float Phase { get; set; }
    public event EventHandler<int>? AlbumSelected;

    public void SetAlbums(IReadOnlyList<Album> albums)
    {
        _albums = albums.ToArray();
        Invalidate();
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
        var center = ClientSize.Width / 2f;
        var cardW = Math.Min(Width * 0.34f, Height * 0.78f);
        var cardH = Math.Min(Height * 0.78f, cardW * 1.15f);
        var gap = cardW * 0.16f;
        for (var offset = -2; offset <= 2; offset++)
        {
            var index = SelectedIndex + offset;
            if (index < 0 || index >= _albums.Length) continue;
            var scale = offset == 0 ? 1f : 0.78f;
            var w = cardW * scale;
            var h = cardH * scale;
            var x = center + offset * (cardW * 0.72f + gap) - w / 2f;
            var y = (Height - h) / 2f - (offset == 0 ? 8 : 0);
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

        if (_albums.Length == 0)
        {
            using var empty = new SolidBrush(Palette.Muted);
            g.DrawString("No hay álbumes para mostrar", Palette.Title, empty, ClientRectangle, Palette.Center);
            return;
        }

        var center = Width / 2f;
        var cardW = Math.Min(Width * 0.34f, Height * 0.78f);
        var cardH = Math.Min(Height * 0.78f, cardW * 1.15f);
        var gap = cardW * 0.16f;

        for (var offset = -2; offset <= 2; offset++)
        {
            var index = SelectedIndex + offset;
            if (index < 0 || index >= _albums.Length) continue;
            var selected = offset == 0;
            var scale = selected ? 1f : 0.78f;
            var w = cardW * scale;
            var h = cardH * scale;
            var x = center + offset * (cardW * 0.72f + gap) - w / 2f;
            var y = (Height - h) / 2f - (selected ? 8 : 0);
            var rect = new RectangleF(x, y, w, h);
            Palette.FillRound(g, rect, 18, selected ? Color.FromArgb(255, 25, 17, 40) : Palette.Card);
            if (selected)
                Palette.GlowRound(g, rect, 18, Palette.Cyan, 0.7f + 0.3f * MathF.Sin(Phase), true);

            var pad = Math.Max(8, w * 0.06f);
            var cover = new RectangleF(x + pad, y + pad, w - pad * 2, w - pad * 2);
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
            var textY = cover.Bottom + 8;
            g.DrawString(_albums[index].Title, selected ? Palette.Title : Palette.BodyBold, title,
                new RectangleF(x + pad, textY, w - pad * 2, 25), Palette.Ellipsis);
            g.DrawString(_albums[index].Artist, Palette.Small, artist,
                new RectangleF(x + pad, textY + 25, w - pad * 2, 20), Palette.Ellipsis);
        }

        using var muted = new SolidBrush(Palette.Muted);
        g.DrawString($"{SelectedIndex + 1} / {_albums.Length}     ·     ← → ÁLBUMES     ·     ↑ ↓ CANCIONES     ·     MANTENER ← / → PARA BUSCAR A–Z",
            Palette.SmallBold, muted, new RectangleF(12, Height - 32, Width - 24, 22), Palette.Center);
    }
}