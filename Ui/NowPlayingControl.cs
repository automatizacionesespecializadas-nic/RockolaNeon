using RockolaNeon.Models;

namespace RockolaNeon.Ui;

sealed class NowPlayingControl : NeonControl
{
    [System.ComponentModel.Browsable(false)]
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public PlaybackView State { get; set; } = new();

    protected override void OnPaint(PaintEventArgs e)
    {
        if (Width < 40 || Height < 40)
            return;

        var graphics = e.Graphics;
        Palette.Prepare(graphics);
        graphics.Clear(Palette.Bg);

        // Conservamos el panel y su marco; la información de pista solo se
        // dibuja cuando existe una reproducción activa o pausada.
        var state = State;
        var accent = Palette.Cycle(state.Phase);
        var frame = new RectangleF(1, 1, Width - 3, Height - 3);
        Palette.FillRound(graphics, frame, 22, Color.FromArgb(255, 10, 8, 18));
        Palette.GlowRound(graphics, RectangleF.Inflate(frame, -1, -1), 22, accent, 0.45f + 0.55f * state.Glow, true);

        if (!state.Active)
        {
            using var idleCreditsBrush = new SolidBrush(Palette.Magenta);
            var idleCredits = $"CRÉDITOS DISPONIBLES: {state.Credits:N0} (+)";
            graphics.DrawString(idleCredits, Palette.BodyBold, idleCreditsBrush,
                new RectangleF(18, 0, Width - 36, Height), Palette.Center);
            return;
        }

        var coverSize = Math.Min(Height - 28, 132);
        var cover = new RectangleF(16, (Height - coverSize) / 2f, coverSize, coverSize);
        using (var clip = Palette.Round(cover, 12))
        {
            graphics.SetClip(clip);
            if (state.Cover != null)
                graphics.DrawImage(state.Cover, cover);
            else
            {
                using var brush = new LinearGradientBrush(cover, Palette.Magenta, Palette.Cyan, 45f);
                graphics.FillRectangle(brush, cover);
            }

            graphics.ResetClip();
        }

        DrawMeter(graphics, new RectangleF(cover.Right + 12, cover.Y, 16, cover.Height), state);

        var textX = cover.Right + 38;
        var textW = Width - textX - 16;
        using var kickerBrush = new SolidBrush(state.Paused ? Palette.Magenta : accent);
        using var titleBrush = new SolidBrush(Palette.Ink);
        using var artistBrush = new SolidBrush(Palette.Cyan);
        using var muted = new SolidBrush(Palette.Muted);
        using var danger = new SolidBrush(Palette.Danger);

        var showingNext = state.ShowNext && !string.IsNullOrWhiteSpace(state.Next);
        var kicker = showingNext ? "SIGUIENTE REPRODUCCIÓN"
            : !state.Active ? "LISTO" : state.Paused ? "EN PAUSA" : "REPRODUCIENDO AHORA";
        if (state.Demo && state.Active && !showingNext)
            kicker += "  ·  MUESTRA";
        graphics.DrawString(kicker, Palette.SmallBold, kickerBrush, new RectangleF(textX, cover.Y - 2, textW * 0.62f, 18), Palette.Ellipsis);

        var queue = state.QueueLeft > 0 ? $"{state.QueueLeft} EN COLA" : state.Active ? "EN CURSO" : "COLA VACÍA";
        graphics.DrawString(queue, Palette.SmallBold, muted, new RectangleF(textX + textW * 0.48f, cover.Y - 2, textW * 0.27f, 18), Palette.Ellipsis);
        using var creditsBrush = new SolidBrush(Palette.Magenta);
        graphics.DrawString($"DISPONIBLES {state.Credits:N0} (+)", Palette.SmallBold, creditsBrush, new RectangleF(textX + textW * 0.70f, cover.Y - 2, textW * 0.30f, 18), Palette.Ellipsis);

        var displayTitle = showingNext ? state.Next : state.Title;
        var displayArtist = showingNext ? state.NextArtist : state.Artist;
        graphics.DrawString(displayTitle, Palette.NowTitle, titleBrush, new RectangleF(textX, cover.Y + 18, textW, 32), Palette.Ellipsis);
        DrawArtistLine(graphics, displayArtist, artistBrush,
            new RectangleF(textX, cover.Y + 50, textW, 24));

        if (!string.IsNullOrEmpty(state.Status))
            graphics.DrawString(state.Status, Palette.Small, danger, new RectangleF(textX, cover.Y + 76, textW, 18), Palette.Ellipsis);

        var bar = new RectangleF(textX, Height - 36, textW, 8);
        DrawProgress(graphics, bar, state, accent);
        graphics.DrawString(Track.Format(state.Position), Palette.Mono, muted, textX, Height - 26);
        var total = Track.Format(state.Duration);
        var totalSize = graphics.MeasureString(total, Palette.Mono);
        graphics.DrawString(total, Palette.Mono, muted, bar.Right - totalSize.Width, Height - 26);
    }

    static void DrawArtistLine(Graphics graphics, string text, Brush brush, RectangleF bounds)
    {
        var size = Palette.BodyBold.Size;
        Font? fitted = null;
        try
        {
            while (size >= 10f)
            {
                fitted?.Dispose();
                fitted = new Font(Palette.BodyBold.FontFamily, size, FontStyle.Bold, GraphicsUnit.Point);
                if (graphics.MeasureString(text, fitted).Width <= bounds.Width)
                    break;
                size -= 1f;
            }
            graphics.DrawString(text, fitted ?? Palette.BodyBold, brush, bounds, Palette.Ellipsis);
        }
        finally
        {
            fitted?.Dispose();
        }
    }

    static void DrawMeter(Graphics graphics, RectangleF bounds, PlaybackView state)
    {
        const int bars = 4;
        var gap = 2f;
        var width = (bounds.Width - gap * (bars - 1)) / bars;
        for (var i = 0; i < bars; i++)
        {
            var level = state.Active && !state.Paused
                ? 0.22f + 0.78f * MathF.Abs(MathF.Sin(state.Phase * (1.15f + i * 0.41f) + i))
                : 0.12f;
            var h = Math.Max(4f, bounds.Height * level);
            var rect = new RectangleF(bounds.X + i * (width + gap), bounds.Bottom - h, Math.Max(1, width), h);
            using var brush = new LinearGradientBrush(rect, Palette.Green, Palette.Magenta, 90f);
            graphics.FillRectangle(brush, rect);
        }
    }

    static void DrawProgress(Graphics graphics, RectangleF bar, PlaybackView state, Color accent)
    {
        Palette.FillRound(graphics, bar, 4, Color.FromArgb(255, 32, 26, 46));
        var ratio = state.Duration.TotalSeconds <= 0
            ? 0
            : Math.Clamp(state.Position.TotalSeconds / state.Duration.TotalSeconds, 0, 1);
        if (ratio > 0.004)
        {
            var fill = new RectangleF(bar.X, bar.Y, Math.Max(8, (float)(bar.Width * ratio)), bar.Height);
            using var brush = new LinearGradientBrush(bar, Palette.Cyan, Palette.Magenta, 0f);
            graphics.FillRectangle(brush, fill);
            var capSize = 10f;
            var cap = new RectangleF(fill.Right - capSize / 2f, fill.Y - 2, capSize, fill.Height + 4);
            using var capBrush = new SolidBrush(Color.FromArgb((int)(160 + 80 * state.Glow), Color.White));
            graphics.FillEllipse(capBrush, cap);
        }

        var sheenX = bar.X + (0.5f + 0.5f * MathF.Sin(state.Phase * 1.3f)) * Math.Max(0, bar.Width - 16);
        using var sheen = new Pen(Color.FromArgb(state.Active ? 110 : 45, accent), 2f);
        graphics.DrawLine(sheen, sheenX, bar.Y - 3, sheenX - 14, bar.Bottom + 3);
    }
}
