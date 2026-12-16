using System.Globalization;
using System.Text;

namespace RockolaNeon.Ui;

static class Palette
{
    public static readonly Color Bg = Color.FromArgb(7, 6, 12);
    public static readonly Color Panel = Color.FromArgb(12, 10, 20);
    public static readonly Color Card = Color.FromArgb(16, 13, 28);
    public static readonly Color Ink = Color.FromArgb(244, 241, 255);
    public static readonly Color Muted = Color.FromArgb(148, 144, 176);
    public static readonly Color Cyan = Color.FromArgb(45, 226, 255);
    public static readonly Color Magenta = Color.FromArgb(255, 61, 206);
    public static readonly Color Purple = Color.FromArgb(168, 85, 255);
    public static readonly Color Green = Color.FromArgb(61, 255, 138);
    public static readonly Color Danger = Color.FromArgb(255, 92, 122);

    public static readonly Font Logo = FontOf("Bahnschrift", 28, FontStyle.Bold);
    public static readonly Font Title = FontOf("Bahnschrift", 15, FontStyle.Bold);
    public static readonly Font Body = FontOf("Segoe UI", 12, FontStyle.Regular);
    public static readonly Font BodyBold = FontOf("Segoe UI", 12, FontStyle.Bold);
    public static readonly Font Small = FontOf("Segoe UI", 9, FontStyle.Regular);
    public static readonly Font SmallBold = FontOf("Segoe UI", 9, FontStyle.Bold);
    public static readonly Font Track = FontOf("Segoe UI", 13, FontStyle.Regular);
    public static readonly Font TrackBold = FontOf("Segoe UI", 13, FontStyle.Bold);
    public static readonly Font NowTitle = FontOf("Bahnschrift", 20, FontStyle.Bold);
    public static readonly Font Letter = FontOf("Bahnschrift", 54, FontStyle.Bold);
    public static readonly Font LetterSmall = FontOf("Bahnschrift", 18, FontStyle.Bold);
    public static readonly Font Mono = FontOf("Consolas", 11, FontStyle.Regular);

    public static readonly StringFormat Ellipsis = new()
    {
        Trimming = StringTrimming.EllipsisCharacter,
        FormatFlags = StringFormatFlags.NoWrap
    };

    public static readonly StringFormat Center = new()
    {
        Alignment = StringAlignment.Center,
        LineAlignment = StringAlignment.Center,
        Trimming = StringTrimming.EllipsisCharacter,
        FormatFlags = StringFormatFlags.NoWrap
    };

    public static readonly StringFormat LeftMiddle = new()
    {
        Alignment = StringAlignment.Near,
        LineAlignment = StringAlignment.Center,
        Trimming = StringTrimming.EllipsisCharacter,
        FormatFlags = StringFormatFlags.NoWrap
    };

    public static Font FontOf(string family, float size, FontStyle style)
    {
        try
        {
            return new Font(family, size, style, GraphicsUnit.Point);
        }
        catch (ArgumentException)
        {
            return new Font(FontFamily.GenericSansSerif, size, style, GraphicsUnit.Point);
        }
    }

    public static char Initial(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return '#';

        foreach (var ch in text.Trim().Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark)
                continue;
            if (char.IsLetter(ch))
            {
                var upper = char.ToUpperInvariant(ch);
                return upper is >= 'A' and <= 'Z' ? upper : '#';
            }

            if (char.IsDigit(ch))
                return '#';
            if (char.IsWhiteSpace(ch) || char.IsPunctuation(ch))
                continue;
            return '#';
        }

        return '#';
    }

    public static Color Lerp(Color a, Color b, float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return Color.FromArgb(
            (int)(a.A + (b.A - a.A) * t),
            (int)(a.R + (b.R - a.R) * t),
            (int)(a.G + (b.G - a.G) * t),
            (int)(a.B + (b.B - a.B) * t));
    }

    public static Color Cycle(float phase)
    {
        ReadOnlySpan<Color> colors = [Cyan, Magenta, Purple, Green];
        var turns = phase / (MathF.PI * 2f);
        turns -= MathF.Floor(turns);
        var scaled = turns * colors.Length;
        var index = (int)scaled % colors.Length;
        var next = (index + 1) % colors.Length;
        return Lerp(colors[index], colors[next], scaled - (int)scaled);
    }

    public static GraphicsPath Round(RectangleF bounds, float radius)
    {
        var path = new GraphicsPath();
        var diameter = Math.Min(radius * 2f, Math.Min(bounds.Width, bounds.Height));
        if (diameter < 1f)
        {
            path.AddRectangle(bounds);
            return path;
        }

        var arc = new RectangleF(bounds.X, bounds.Y, diameter, diameter);
        path.AddArc(arc, 180, 90);
        arc.X = bounds.Right - diameter;
        path.AddArc(arc, 270, 90);
        arc.Y = bounds.Bottom - diameter;
        path.AddArc(arc, 0, 90);
        arc.X = bounds.X;
        path.AddArc(arc, 90, 90);
        path.CloseFigure();
        return path;
    }

    public static void Prepare(Graphics graphics)
    {
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
        graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
        graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
    }

    public static void FillRound(Graphics graphics, RectangleF bounds, float radius, Color color)
    {
        using var path = Round(bounds, radius);
        using var brush = new SolidBrush(color);
        graphics.FillPath(brush, path);
    }

    public static void GlowRound(Graphics graphics, RectangleF bounds, float radius, Color color, float strength, bool active)
    {
        if (active)
        {
            foreach (var width in new[] { 14f, 8f, 4f })
            {
                var alpha = (int)((width == 14f ? 28 : width == 8f ? 55 : 150) * strength);
                using var path = Round(RectangleF.Inflate(bounds, width * 0.15f, width * 0.15f), radius + 2);
                using var pen = new Pen(Color.FromArgb(Math.Clamp(alpha, 0, 255), color), width);
                graphics.DrawPath(pen, path);
            }
        }

        using var outline = Round(bounds, radius);
        using var border = new Pen(Color.FromArgb(active ? 230 : 80, color), active ? 2.2f : 1.1f);
        graphics.DrawPath(border, outline);
    }

    public static void Corners(Graphics graphics, RectangleF bounds, Color color, float length)
    {
        using var pen = new Pen(color, 2.4f)
        {
            StartCap = System.Drawing.Drawing2D.LineCap.Round,
            EndCap = System.Drawing.Drawing2D.LineCap.Round
        };
        graphics.DrawLine(pen, bounds.Left, bounds.Top + 10, bounds.Left, bounds.Top + 10 + length);
        graphics.DrawLine(pen, bounds.Left + 10, bounds.Top, bounds.Left + 10 + length, bounds.Top);
        graphics.DrawLine(pen, bounds.Right, bounds.Top + 10, bounds.Right, bounds.Top + 10 + length);
        graphics.DrawLine(pen, bounds.Right - 10, bounds.Top, bounds.Right - 10 - length, bounds.Top);
        graphics.DrawLine(pen, bounds.Left, bounds.Bottom - 10, bounds.Left, bounds.Bottom - 10 - length);
        graphics.DrawLine(pen, bounds.Left + 10, bounds.Bottom, bounds.Left + 10 + length, bounds.Bottom);
        graphics.DrawLine(pen, bounds.Right, bounds.Bottom - 10, bounds.Right, bounds.Bottom - 10 - length);
        graphics.DrawLine(pen, bounds.Right - 10, bounds.Bottom, bounds.Right - 10 - length, bounds.Bottom);
    }
}

abstract class NeonControl : Control
{
    protected NeonControl()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        TabStop = false;
        BackColor = Palette.Bg;
    }
}
