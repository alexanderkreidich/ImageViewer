using ImageMagick;
using ImageViewer.Core.Imaging;

namespace ImageViewer.Core.Metadata;

public interface IImageInfoReader
{
    ImageFileInfo Read(string path);
}

/// <summary>Читает сведения о файле из его заголовка.</summary>
public sealed class ImageFileInfoReader : IImageInfoReader
{
    private const double CentimetersPerInch = 2.54;

    public ImageFileInfo Read(string path)
    {
        using var image = MagickFile.Open(path, pixels: false);
        var file = new FileInfo(path);
        var isJpeg = image.Format is MagickFormat.Jpeg or MagickFormat.Jpg;
        return new ImageFileInfo
        {
            FilePath = file.FullName,
            FileSize = file.Length,
            Modified = file.LastWriteTime,
            Format = image.Format.ToString().ToUpperInvariant(),
            FormatDescription = MagickFormatInfo.Create(image.Format)?.Description ?? "",
            ColorSpace = isJpeg && image.ColorSpace == ColorSpace.sRGB ? "YCbCr" : image.ColorSpace.ToString(),
            Compression = image.Compression == CompressionMethod.Undefined ? null : image.Compression.ToString(),
            JpegQuality = isJpeg ? (int)image.Quality : null,
            Size = MagickFile.DisplaySize(image),
            BitsPerPixel = (int)image.Depth * ChannelCount(image),
            Dpi = ReadDpi(image.Density),
            Comment = string.IsNullOrWhiteSpace(image.Comment) ? null : image.Comment.Trim(),
            ColorProfile = image.GetColorProfile()?.Description,
            Exif = image.GetExifProfile() is { } profile ? ExifFormatter.Format(profile) : [],
        };
    }

    private static int ChannelCount(MagickImage image)
    {
        var colors = image.ColorSpace switch
        {
            ColorSpace.Gray or ColorSpace.LinearGray => 1,
            ColorSpace.CMYK => 4,
            _ => 3,
        };
        return image.HasAlpha ? colors + 1 : colors;
    }

    private static Dpi? ReadDpi(Density density) => density switch
    {
        { X: <= 0 } or { Y: <= 0 } => null,
        { Units: DensityUnit.PixelsPerInch } => new Dpi(density.X, density.Y),
        { Units: DensityUnit.PixelsPerCentimeter } =>
            new Dpi(density.X * CentimetersPerInch, density.Y * CentimetersPerInch),
        _ => null,
    };
}
