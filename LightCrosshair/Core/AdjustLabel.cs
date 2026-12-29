using System.Drawing.Text;

namespace LightCrosshair.Core;

/// <summary>The click-through card that shows the values while adjust mode is on.</summary>
internal sealed class AdjustLabel : LayeredWindow
{
    public AdjustLabel() => Text = "LightCrosshair adjust";

    /// <summary>Draws the text centered under <paramref name="anchor"/>, or above it near the screen's bottom edge.</summary>
    public void ShowText(string text, bool rightToLeft, Rectangle anchor, Rectangle screen, int dpi)
    {
        float scale = dpi / 96f;
        using var font = new Font("Segoe UI", 12 * scale, GraphicsUnit.Pixel);
        using var format = new StringFormat { Alignment = StringAlignment.Center };
        if (rightToLeft) format.FormatFlags = StringFormatFlags.DirectionRightToLeft;
        int padding = (int)(8 * scale), gap = (int)(16 * scale);
        Size size;
        using (var measure = Graphics.FromHwnd(Handle))
        {
            var measured = measure.MeasureString(text, font, screen.Width - 2 * padding, format);
            size = new((int)Math.Ceiling(measured.Width) + 2 * padding, (int)Math.Ceiling(measured.Height) + 2 * padding);
        }
        int x = Math.Clamp(anchor.Left + anchor.Width / 2 - size.Width / 2, screen.Left, Math.Max(screen.Left, screen.Right - size.Width));
        int y = anchor.Bottom + gap;
        if (y + size.Height > screen.Bottom) y = anchor.Top - gap - size.Height;
        Present(new(new(x, y), size), g =>
        {
            using var back = new SolidBrush(Color.FromArgb(225, 24, 26, 30));
            g.FillRectangle(back, new Rectangle(Point.Empty, size));
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            g.DrawString(text, font, Brushes.White, new RectangleF(padding, padding, size.Width - 2 * padding, size.Height - 2 * padding), format);
        });
        if (!Visible) Show();
        ReinforceTopmost();
    }
}
