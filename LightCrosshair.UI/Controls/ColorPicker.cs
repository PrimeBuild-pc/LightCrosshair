using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using LightCrosshair.UI.Localization;

namespace LightCrosshair.UI.Controls;

/// <summary>Content of the ColorField popup. The pad and the hue strip are for the mouse; the sliders are the keyboard and screen-reader way.</summary>
internal sealed class ColorPicker : StackPanel
{
    private const double PadWidth = 248;
    private const double PadHeight = 136;

    private readonly Border _hueFill = new();
    private readonly FrameworkElement _padMarker = Marker();
    private readonly FrameworkElement _stripMarker = Marker();
    private readonly NumberSlider _hueSlider = new() { Maximum = 360 };
    private readonly NumberSlider _saturationSlider = new();
    private readonly NumberSlider _brightnessSlider = new();
    private double _hue, _saturation, _brightness;
    private bool _showing;

    public ColorPicker()
    {
        Width = PadWidth;
        var pad = new Grid { Height = PadHeight, FlowDirection = FlowDirection.LeftToRight, Cursor = Cursors.Cross };
        pad.Children.Add(_hueFill);
        pad.Children.Add(new Border { Background = Gradient(horizontal: true, Colors.White, Color.FromArgb(0, 255, 255, 255)) });
        pad.Children.Add(new Border { Background = Gradient(horizontal: false, Color.FromArgb(0, 0, 0, 0), Colors.Black) });
        pad.Children.Add(OnCanvas(_padMarker));
        Track(pad, (x, y) => Pick(_hue, x * 100, (1 - y) * 100));

        // 32 px tall to be easy to hit; only the middle is painted.
        var strip = new Grid { Height = 32, Margin = new Thickness(0, 8, 0, 0), Background = Brushes.Transparent, FlowDirection = FlowDirection.LeftToRight, Cursor = Cursors.Cross };
        strip.Children.Add(new Border
        {
            Height = 12,
            Background = Gradient(horizontal: true, Colors.Red, Colors.Yellow, Colors.Lime, Colors.Cyan, Colors.Blue, Colors.Magenta, Colors.Red),
        });
        strip.Children.Add(OnCanvas(_stripMarker));
        Track(strip, (x, _) => Pick(x * 360, _saturation, _brightness));

        Children.Add(pad);
        Children.Add(strip);
        foreach (var slider in new[] { _hueSlider, _saturationSlider, _brightnessSlider })
        {
            slider.DragStartedCommand = new Relay(() => EditStarted?.Invoke());
            slider.DragCompletedCommand = new Relay(() => EditCompleted?.Invoke());
            slider.ValueChanged += (_, _) =>
            {
                if (!_showing) Pick(_hueSlider.Value, _saturationSlider.Value, _brightnessSlider.Value);
            };
            Children.Add(slider);
        }
    }

    public event Action<string>? Picked;
    public event Action? EditStarted;
    public event Action? EditCompleted;

    public void Localize()
    {
        _hueSlider.Caption = Loc.Instance["Studio_Hue"];
        _saturationSlider.Caption = Loc.Instance["Studio_Saturation"];
        _brightnessSlider.Caption = Loc.Instance["Studio_Brightness"];
        _hueSlider.Unit = Loc.Instance["Unit_Deg"];
        _saturationSlider.Unit = _brightnessSlider.Unit = Loc.Instance["Unit_Percent"];
    }

    public void Show(string hex)
    {
        // The hex value cannot carry the hue of a gray or the saturation of black: keep what the user chose.
        if (!string.Equals(ToHex(_hue, _saturation, _brightness), hex, StringComparison.OrdinalIgnoreCase))
        {
            var (hue, saturation, brightness) = FromHex(hex);
            if (saturation > 0) _hue = hue;
            if (brightness > 0) _saturation = saturation;
            _brightness = brightness;
        }
        Refresh();
    }

    private void Pick(double hue, double saturation, double brightness)
    {
        (_hue, _saturation, _brightness) = (hue, saturation, brightness);
        Refresh();
        Picked?.Invoke(ToHex(hue, saturation, brightness));
    }

    private void Refresh()
    {
        _showing = true;
        _hueSlider.Value = _hue;
        _saturationSlider.Value = _saturation;
        _brightnessSlider.Value = _brightness;
        _showing = false;
        _hueFill.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(ToHex(_hue, 100, 100)));
        Place(_padMarker, _saturation / 100 * PadWidth, (1 - _brightness / 100) * PadHeight);
        Place(_stripMarker, _hue / 360 * PadWidth, 16);
    }

    internal static string ToHex(double hue, double saturation, double brightness)
    {
        double s = saturation / 100, v = brightness / 100;
        int Channel(double n)
        {
            var k = (n + hue / 60) % 6;
            return (int)Math.Round(255 * (v - v * s * Math.Clamp(Math.Min(k, 4 - k), 0, 1)));
        }
        return string.Create(CultureInfo.InvariantCulture, $"#{Channel(5):X2}{Channel(3):X2}{Channel(1):X2}");
    }

    internal static (double Hue, double Saturation, double Brightness) FromHex(string hex)
    {
        var rgb = Convert.ToInt32(hex[1..], 16);
        double r = rgb >> 16 & 255, g = rgb >> 8 & 255, b = rgb & 255;
        var max = Math.Max(r, Math.Max(g, b));
        var range = max - Math.Min(r, Math.Min(g, b));
        var hue = range == 0 ? 0
            : max == r ? ((g - b) / range + 6) % 6
            : max == g ? (b - r) / range + 2
            : (r - g) / range + 4;
        return (hue * 60, max == 0 ? 0 : range / max * 100, max / 255 * 100);
    }

    private void Track(Grid area, Action<double, double> pick)
    {
        void At(MouseEventArgs e)
        {
            var point = e.GetPosition(area);
            pick(Math.Clamp(point.X / area.ActualWidth, 0, 1), Math.Clamp(point.Y / area.ActualHeight, 0, 1));
        }
        area.MouseLeftButtonDown += (_, e) =>
        {
            EditStarted?.Invoke();
            area.CaptureMouse();
            At(e);
            e.Handled = true;
        };
        area.MouseMove += (_, e) => { if (area.IsMouseCaptured) At(e); };
        area.MouseLeftButtonUp += (_, _) => area.ReleaseMouseCapture();
        area.LostMouseCapture += (_, _) => EditCompleted?.Invoke();
    }

    private static LinearGradientBrush Gradient(bool horizontal, params Color[] colors)
    {
        var brush = new LinearGradientBrush { EndPoint = horizontal ? new Point(1, 0) : new Point(0, 1) };
        for (var i = 0; i < colors.Length; i++)
            brush.GradientStops.Add(new GradientStop(colors[i], (double)i / (colors.Length - 1)));
        brush.Freeze();
        return brush;
    }

    private static Canvas OnCanvas(UIElement marker) => new() { Children = { marker } };

    // White ring with a dark edge: readable on every color.
    private static FrameworkElement Marker() => new Grid
    {
        Width = 14,
        Height = 14,
        IsHitTestVisible = false,
        Children =
        {
            new Ellipse { Stroke = Brushes.Black, StrokeThickness = 4 },
            new Ellipse { Stroke = Brushes.White, StrokeThickness = 2, Margin = new Thickness(1) },
        },
    };

    private static void Place(FrameworkElement marker, double x, double y)
    {
        Canvas.SetLeft(marker, x - marker.Width / 2);
        Canvas.SetTop(marker, y - marker.Height / 2);
    }

    private sealed class Relay(Action action) : ICommand
    {
        public event EventHandler? CanExecuteChanged { add { } remove { } }
        public bool CanExecute(object? parameter) => true;
        public void Execute(object? parameter) => action();
    }
}
