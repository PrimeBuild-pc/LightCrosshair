using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SharpVectors.Converters;
using SharpVectors.Dom;
using SharpVectors.Renderers.Wpf;

namespace LightCrosshair.UI.Services;

/// <summary>
/// The Core only stores PNG. Every other format is converted here, in the UI process, to a temporary PNG
/// that is deleted after the import.
/// </summary>
public sealed class ImageToPng : IDisposable
{
    /// <summary>Longest side of a rasterized SVG; the layer's image scale covers smaller and larger.</summary>
    public const int SvgSide = 128;

    private const long MaxSourceBytes = 32 * 1024 * 1024;
    private const long MaxSourcePixels = 64L * 1024 * 1024;

    private readonly bool _temporary;

    private ImageToPng(string path, bool temporary)
    {
        Path = path;
        _temporary = temporary;
    }

    public string Path { get; }

    public static bool IsSupported(string path)
        => System.IO.Path.GetExtension(path).ToLowerInvariant() is ".png" or ".jpg" or ".jpeg" or ".bmp" or ".webp" or ".svg";

    /// <summary>SVG must be converted on the UI thread (WPF rendering); raster formats on any thread.</summary>
    /// <exception cref="ImageImportException">The file cannot be read; carries the message to show.</exception>
    public static ImageToPng Convert(string path)
    {
        if (!IsSupported(path)) throw new ImageImportException("Error_ImageFormat");
        var extension = System.IO.Path.GetExtension(path).ToLowerInvariant();
        try
        {
            var info = new FileInfo(path);
            if (!info.Exists || info.Length > MaxSourceBytes) throw new ImageImportException("Error_ImageRead");
            BitmapSource image;
            if (extension == ".svg") image = RasterizeSvg(path);
            else
            {
                using var stream = File.OpenRead(path);
                // Delayed creation: check the dimensions before any pixel is decoded.
                var probe = BitmapDecoder.Create(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None).Frames[0];
                int width = probe.PixelWidth, height = probe.PixelHeight;
                if (width < 1 || height < 1 || (long)width * height > MaxSourcePixels) throw new ImageImportException("Error_ImageRead");
                var fits = Math.Max(width, height) <= ContractInfo.MaxImageSidePx;
                // A PNG the Core accepts as it is goes through untouched.
                if (fits && extension == ".png" && info.Length <= ContractInfo.MaxImageBytes) return new ImageToPng(path, false);
                stream.Position = 0;
                image = BitmapDecoder.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames[0];
                if (!fits)
                {
                    var scale = (double)ContractInfo.MaxImageSidePx / Math.Max(width, height);
                    image = new TransformedBitmap(image, new ScaleTransform(scale, scale));
                }
            }
            return Save(image);
        }
        catch (ImageImportException) { throw; }
        catch (Exception)
        {
            // Windows decodes WEBP through an optional codec, so a failure there most likely means it is missing.
            throw new ImageImportException(extension == ".webp" ? "Error_ImageWebp" : "Error_ImageRead");
        }
    }

    private static BitmapSource RasterizeSvg(string path)
    {
        // External resources are ignored: an SVG must not make the app open other files or web addresses.
        var settings = new WpfDrawingSettings
        {
            IncludeRuntime = false,
            TextAsGeometry = true,
            // The viewBox, not the painted area, decides the size and center of the result.
            EnsureViewboxSize = true, EnsureViewboxPosition = true,
            ExternalResourcesAccessMode = ExternalResourcesAccessModes.Ignore,
        };
        using var reader = new FileSvgReader(settings);
        using var stream = File.OpenRead(path);
        var drawing = reader.Read(stream);
        var bounds = drawing?.Bounds ?? Rect.Empty;
        if (bounds.IsEmpty || !(bounds.Width > 0) || !(bounds.Height > 0)) throw new ImageImportException("Error_ImageRead");
        var scale = SvgSide / Math.Max(bounds.Width, bounds.Height);
        int width = Math.Max(1, (int)Math.Round(bounds.Width * scale)), height = Math.Max(1, (int)Math.Round(bounds.Height * scale));
        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen())
        {
            context.PushTransform(new ScaleTransform(scale, scale));
            context.PushTransform(new TranslateTransform(-bounds.X, -bounds.Y));
            context.DrawDrawing(drawing);
        }
        var target = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        target.Render(visual);
        return target;
    }

    private static ImageToPng Save(BitmapSource image)
    {
        var path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "lightcrosshair-" + Guid.NewGuid().ToString("N") + ".png");
        var result = new ImageToPng(path, true);
        try
        {
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(image));
            using var output = File.Create(path);
            encoder.Save(output);
        }
        catch
        {
            result.Dispose();
            throw;
        }
        return result;
    }

    public void Dispose()
    {
        if (!_temporary) return;
        try { File.Delete(Path); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }
}

/// <summary>A source image that cannot be imported; <see cref="MessageKey"/> is a UI string.</summary>
public sealed class ImageImportException(string messageKey) : Exception(messageKey)
{
    public string MessageKey { get; } = messageKey;
}
