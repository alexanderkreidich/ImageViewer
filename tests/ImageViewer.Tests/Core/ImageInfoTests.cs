using ImageMagick;
using ImageViewer.Core.Imaging;
using ImageViewer.Core.Metadata;

namespace ImageViewer.Tests.Core;

public sealed class ImageInfoTests : IDisposable
{
    private readonly TestImages _images = new();

    public void Dispose() => _images.Dispose();

    [Fact]
    public void ReadsFileAttributesAndExif()
    {
        var path = _images.Add("photo.jpg", configure: image =>
        {
            var exif = new ExifProfile();
            exif.SetValue(ExifTag.Make, "Canon");
            exif.SetValue(ExifTag.Model, "EOS R5");
            exif.SetValue(ExifTag.DateTimeOriginal, "2024:01:05 14:38:18");
            exif.SetValue(ExifTag.ExposureTime, new Rational(1, 125));
            exif.SetValue(ExifTag.FNumber, new Rational(28, 10));
            exif.SetValue(ExifTag.ISOSpeedRatings, new ushort[] { 200 });
            exif.SetValue(ExifTag.GPSLatitude, [new Rational(55, 1), new Rational(45, 1), new Rational(0, 1)]);
            exif.SetValue(ExifTag.GPSLatitudeRef, "N");
            exif.SetValue(ExifTag.GPSLongitude, [new Rational(37, 1), new Rational(30, 1), new Rational(0, 1)]);
            exif.SetValue(ExifTag.GPSLongitudeRef, "E");
            image.SetProfile(exif);
            image.Comment = "Скан с обложки";
            image.Density = new Density(1200, DensityUnit.PixelsPerInch);
        });

        var info = new ImageFileInfoReader().Read(path);

        Assert.Equal("JPEG", info.Format);
        Assert.Equal("YCbCr", info.ColorSpace);
        Assert.Equal(new ImageSize(120, 80), info.Size);
        Assert.Equal(24, info.BitsPerPixel);
        Assert.Equal(new Dpi(1200, 1200), info.Dpi);
        Assert.Equal("Скан с обложки", info.Comment);
        Assert.Equal(new FileInfo(path).Length, info.FileSize);
        Assert.Equal("Canon", Exif("Фирма"));
        Assert.Equal("EOS R5", Exif("Камера"));
        Assert.Equal("2024-01-05 14:38:18", Exif("Дата съёмки"));
        Assert.Equal("1/125 с", Exif("Выдержка"));
        Assert.Equal("f/2.8", Exif("Диафрагма"));
        Assert.Equal("200", Exif("ISO"));
        Assert.Equal("55.750000° N, 37.500000° E", Exif("GPS"));

        string Exif(string name) => info.Exif.Single(item => item.Name == name).Value;
    }

    [Fact]
    public void ReadsFileWithoutExif()
    {
        var info = new ImageFileInfoReader().Read(_images.Add("plain.png"));

        Assert.Equal("PNG", info.Format);
        Assert.Empty(info.Exif);
        Assert.Null(info.Comment);
        Assert.Null(info.JpegQuality);
    }
}
