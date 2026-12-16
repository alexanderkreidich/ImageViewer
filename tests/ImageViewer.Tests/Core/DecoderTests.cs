using System.Runtime.InteropServices;
using ImageMagick;
using ImageViewer.Core.Imaging;

namespace ImageViewer.Tests.Core;

public sealed class DecoderTests : IDisposable
{
    private readonly TestImages _images = new();
    private readonly MagickImageDecoder _decoder = new();

    public void Dispose() => _images.Dispose();

    [Theory]
    [InlineData("a.png")]
    [InlineData("a.jpg")]
    [InlineData("a.tiff")]
    [InlineData("a.webp")]
    [InlineData("a.avif")]
    [InlineData("a.bmp")]
    [InlineData("a.gif")]
    [InlineData("a.jp2")]
    [InlineData("a.jxl")]
    [InlineData("a.tga")]
    [InlineData("a.psd")]
    public void DecodesSupportedFormats(string name)
    {
        Assert.True(ImageFormats.IsSupported(name));
        var path = _images.Add(name);

        using var image = _decoder.Decode(path);

        Assert.Equal(new ImageSize(120, 80), _decoder.ReadSize(path));
        Assert.Equal((120, 80), (image.Width, image.Height));
        AssertColor(image, 30, 20, red: 255, green: 0, blue: 0);
        AssertColor(image, 90, 20, red: 0, green: 255, blue: 0);
        AssertColor(image, 30, 60, red: 0, green: 0, blue: 255);
        AssertColor(image, 90, 60, red: 255, green: 255, blue: 255);
    }

    [Fact]
    public void DecodesHeifAndAppliesExifRotation()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Assets", "rotated.heic");

        using var image = _decoder.Decode(path);

        Assert.Equal(new ImageSize(80, 120), _decoder.ReadSize(path));
        AssertRotatedClockwise(image);
    }

    [Fact]
    public void AppliesExifRotationToJpeg()
    {
        var path = _images.Add("rotated.jpg", configure: image =>
        {
            var exif = new ExifProfile();
            exif.SetValue(ExifTag.Orientation, (ushort)6);
            image.SetProfile(exif);
            image.Orientation = Orientation.RightTop;
        });

        using var image = _decoder.Decode(path);

        Assert.Equal(new ImageSize(80, 120), _decoder.ReadSize(path));
        AssertRotatedClockwise(image);
    }

    [Fact]
    public void DecodesGrayscaleWithEqualChannels()
    {
        var path = _images.Add("gray.png", configure: image => image.ColorSpace = ColorSpace.Gray);

        using var image = _decoder.Decode(path);

        var (blue, green, red, _) = Pixel(image, 90, 20);
        Assert.InRange(green, 100, 254);
        Assert.Equal((green, green), (red, blue));
    }

    [Fact]
    public void DecodesCmykAsRgb()
    {
        var path = _images.Add("cmyk.jpg", configure: image => image.ColorSpace = ColorSpace.CMYK);

        using var image = _decoder.Decode(path);

        AssertColor(image, 30, 20, red: 255, green: 0, blue: 0);
    }

    [Fact]
    public void PremultipliesTransparentPixels()
    {
        var path = _images.PathOf("alpha.png");
        using (var source = new MagickImage(new MagickColor(255, 0, 0, 128), 10, 10))
        {
            source.Write(path);
        }

        using var image = _decoder.Decode(path);

        Assert.True(image.HasAlpha);
        Assert.Equal((0, 0, 128, 128), Pixel(image, 5, 5));
    }

    [Fact]
    public void OpensFileWhoseNameContainsImageMagickSyntax()
    {
        _images.Add("plain.png");
        var path = _images.PathOf("фото[1] %d.png");
        File.Move(_images.PathOf("plain.png"), path);

        using var image = _decoder.Decode(path);

        Assert.Equal(120, image.Width);
    }

    [Fact]
    public void ReportsDamagedFile()
    {
        var path = _images.AddText("broken.jpg", "это не изображение");

        var error = Assert.Throws<ImageDecodeException>(() => _decoder.Decode(path));

        Assert.Contains("broken.jpg", error.Message);
    }

    [Fact]
    public void BuildsPyramidForLargeImage()
    {
        var path = _images.Add("large.png", 9000, 1001);

        using var image = _decoder.Decode(path);

        Assert.Equal([9000, 4500, 2250], image.Levels.Select(level => level.Width));
        Assert.Equal(image.ByteSize, DecodedImage.EstimateBytes(_decoder.ReadSize(path)));
        Assert.Equal(0, image.SelectLevel(1));
        Assert.Equal(0, image.SelectLevel(0.6));
        Assert.Equal(1, image.SelectLevel(0.5));
        Assert.Equal(2, image.SelectLevel(0.1));
        AssertColor(image, 500, 100, red: 255, green: 0, blue: 0, level: 2);
        AssertColor(image, 2000, 200, red: 255, green: 255, blue: 255, level: 2);
    }

    [Fact]
    public void HistogramCountsEveryPixelOncePerChannel()
    {
        using var image = _decoder.Decode(_images.Add("a.png"));

        var histogram = image.ComputeHistogram();

        // Красный канал полон в красном и белом квадрантах, то есть в половине пикселей.
        Assert.Equal(120 * 80 / 2, histogram.Red[255]);
        Assert.Equal(120 * 80 / 2, histogram.Red[0]);
        Assert.Equal(120 * 80, histogram.Luminance.Sum());
        Assert.Equal(120 * 80 / 4, histogram.Luminance[255]);
    }

    private static void AssertRotatedClockwise(DecodedImage image)
    {
        // После поворота по часовой стрелке левый нижний синий квадрант оказывается слева вверху.
        Assert.Equal((80, 120), (image.Width, image.Height));
        AssertColor(image, 20, 30, red: 0, green: 0, blue: 255);
        AssertColor(image, 60, 30, red: 255, green: 0, blue: 0);
        AssertColor(image, 60, 90, red: 0, green: 255, blue: 0);
    }

    private static void AssertColor(DecodedImage image, int x, int y, int red, int green, int blue, int level = 0)
    {
        const int tolerance = 12;
        var actual = Pixel(image, x, y, level);
        Assert.InRange(actual.Red, red - tolerance, red + tolerance);
        Assert.InRange(actual.Green, green - tolerance, green + tolerance);
        Assert.InRange(actual.Blue, blue - tolerance, blue + tolerance);
        Assert.Equal(255, actual.Alpha);
    }

    private static (int Blue, int Green, int Red, int Alpha) Pixel(DecodedImage image, int x, int y, int level = 0)
    {
        var buffer = image.Levels[level];
        var bytes = new byte[4];
        Marshal.Copy(buffer.Address + ((nint)y * buffer.Stride) + (x * 4), bytes, 0, 4);
        return (bytes[0], bytes[1], bytes[2], bytes[3]);
    }
}
