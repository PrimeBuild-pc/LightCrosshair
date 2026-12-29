using System.Drawing.Drawing2D;
using LightCrosshair.Contracts;

namespace LightCrosshair.Core;

// Fixed reference points against motion sickness. One tiny click-through window per dot, so memory does not
// grow with the screen resolution, and nothing is redrawn until the area or the settings change.
internal sealed class MotionDots : IDisposable
{
    private readonly List<LayeredWindow> _windows = [];
    private string? _key;

    /// <summary>Window rectangles in screen pixels, one per dot.</summary>
    internal static Rectangle[] Layout(Rectangle area, MotionDotsSettings settings)
    {
        int size = settings.Size + 2, margin = Math.Max(24, settings.Size * 2);
        int left = area.Left + margin, right = area.Right - margin - size;
        Rectangle Dot(int x, int y) => new(x, y, size, size);
        if (settings.Layout == MotionDotsLayout.Corners)
        {
            int top = area.Top + margin, bottom = area.Bottom - margin - size;
            return [Dot(left, top), Dot(right, top), Dot(left, bottom), Dot(right, bottom)];
        }
        return Enumerable.Range(1, 3).SelectMany(i =>
        {
            int y = area.Top + area.Height * i / 4 - size / 2;
            return new[] { Dot(left, y), Dot(right, y) };
        }).ToArray();
    }

    public void Show(Rectangle area, MotionDotsSettings settings)
    {
        var rects = Layout(area, settings);
        string key = string.Join(";", rects) + settings.Opacity;
        if (key != _key)
        {
            while (_windows.Count > rects.Length) { _windows[^1].Dispose(); _windows.RemoveAt(_windows.Count - 1); }
            // A title of its own: the performance scripts find the crosshair window by its title.
            while (_windows.Count < rects.Length) _windows.Add(new LayeredWindow { Text = "LightCrosshair Dot" });
            int alpha = settings.Opacity * 255 / 100;
            for (int i = 0; i < rects.Length; i++)
                _windows[i].Present(rects[i], graphics =>
                {
                    graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    var dot = new RectangleF(1, 1, settings.Size, settings.Size);
                    using var fill = new SolidBrush(Color.FromArgb(alpha, Color.White));
                    using var edge = new Pen(Color.FromArgb(alpha, Color.Black), 1.5f);
                    graphics.FillEllipse(fill, dot);
                    graphics.DrawEllipse(edge, dot);
                });
            _key = key;
        }
        foreach (var window in _windows)
        {
            if (!window.Visible) window.Show();
            window.ReinforceTopmost();
        }
    }

    /// <summary>Releases the windows: an option that is off costs nothing.</summary>
    public void Hide()
    {
        foreach (var window in _windows) window.Dispose();
        _windows.Clear();
        _key = null;
    }

    public void Reinforce() { foreach (var window in _windows) window.ReinforceTopmost(); }

    /// <summary>Forces a redraw on the next Show, after a display change.</summary>
    public void Invalidate() => _key = null;

    public void Dispose() => Hide();
}
