using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using LightCrosshair.Contracts;
using LightCrosshair.UI.Core;
using LightCrosshair.UI.Services;
using LightCrosshair.UI.ViewModels;
using Xunit;

namespace LightCrosshair.UI.Tests;

public sealed class ImageImportTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("lc-import-").FullName;

    public void Dispose() => Directory.Delete(_directory, true);

    [Theory]
    [InlineData(".jpg")]
    [InlineData(".bmp")]
    public void RasterFilesBecomeAPngNoLargerThanTheLimit(string extension) => UiSta.Run(() =>
    {
        using var image = ImageToPng.Convert(Raster(extension, 2000, 1000));
        var frame = Frame(image.Path);
        Assert.Equal((512, 256), (frame.PixelWidth, frame.PixelHeight));
        Assert.EndsWith(".png", image.Path);
    });

    [Fact]
    public void ASmallPngIsPassedThroughUntouched() => UiSta.Run(() =>
    {
        var path = Raster(".png", 32, 16);
        using var image = ImageToPng.Convert(path);
        Assert.Equal(path, image.Path);
    });

    [Fact]
    public void SvgKeepsItsViewBoxSoOffCenterArtStaysOffCenter() => UiSta.Run(() =>
    {
        var path = Write("corner.svg", "<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 100 100'><rect x='50' y='0' width='50' height='50' fill='#ff0000'/></svg>");
        using var image = ImageToPng.Convert(path);
        var frame = new FormatConvertedBitmap(Frame(image.Path), PixelFormats.Bgra32, null, 0);
        Assert.Equal((128, 128), (frame.PixelWidth, frame.PixelHeight));
        var pixels = new byte[128 * 128 * 4];
        frame.CopyPixels(pixels, 128 * 4, 0);
        byte Alpha(int x, int y) => pixels[(y * 128 + x) * 4 + 3];
        Assert.Equal(255, Alpha(96, 32));
        Assert.Equal(0, Alpha(32, 32));
        Assert.Equal(0, Alpha(96, 96));
    });

    [Theory]
    [InlineData("a.gif", "Error_ImageFormat")]
    [InlineData("a.png", "Error_ImageRead")]
    [InlineData("a.jpg", "Error_ImageRead")]
    [InlineData("a.svg", "Error_ImageRead")]
    [InlineData("a.webp", "Error_ImageWebp")]
    public void UnreadableFilesSayWhy(string name, string key) => UiSta.Run(() =>
    {
        var path = Write(name, "not an image");
        Assert.Equal(key, Assert.Throws<ImageImportException>(() => ImageToPng.Convert(path)).MessageKey);
    });

    [Fact]
    public async Task DroppedFilesBecomeLayersAndABadOneIsReported()
    {
        var core = new FakeCoreClient(new InlineMarshaler());
        await core.ConnectAsync();
        var studio = new StudioViewModel(core, new FakeUi());
        studio.Load(new CrosshairDesign { Name = "Test", Layers = [] });

        await studio.ImportFilesAsync([Write("bad.jpg", "x"), Raster(".png", 8, 8), Raster(".bmp", 8, 8)]);

        Assert.Equal(2, studio.Rows.Count);
        Assert.All(studio.Rows, row => Assert.Equal(LayerKind.Image, row.Layer.Kind));
        Assert.NotEmpty(studio.Error);
    }

    private string Write(string name, string content)
    {
        var path = Path.Combine(_directory, name);
        File.WriteAllText(path, content);
        return path;
    }

    private string Raster(string extension, int width, int height)
    {
        BitmapEncoder encoder = extension switch
        {
            ".jpg" => new JpegBitmapEncoder(),
            ".bmp" => new BmpBitmapEncoder(),
            _ => new PngBitmapEncoder(),
        };
        encoder.Frames.Add(BitmapFrame.Create(BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgr32, null, new byte[width * height * 4], width * 4)));
        var path = Path.Combine(_directory, Guid.NewGuid().ToString("N") + extension);
        using var stream = File.Create(path);
        encoder.Save(stream);
        return path;
    }

    private static BitmapSource Frame(string path)
    {
        using var stream = File.OpenRead(path);
        return BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
    }
}
