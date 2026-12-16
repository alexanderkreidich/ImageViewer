using ImageMagick;

namespace ImageViewer.Core.Imaging;

/// <summary>Открытие файлов через ImageMagick.</summary>
internal static class MagickFile
{
    /// <summary>
    /// Открывает первый кадр файла. Читаем через поток, а не по имени: ImageMagick
    /// разбирает в именах спецсимволы, и «фото[1].jpg» по имени не открылся бы.
    /// </summary>
    public static MagickImage Open(string path, bool pixels)
    {
        try
        {
            using var stream = File.OpenRead(path);
            try
            {
                return Read(stream, pixels, MagickFormat.Unknown);
            }
            catch (MagickMissingDelegateErrorException) when (FormatFromExtension(path) is { } format)
            {
                // У TGA нет сигнатуры в начале файла, поэтому формат подсказывает расширение.
                stream.Position = 0;
                return Read(stream, pixels, format);
            }
        }
        catch (Exception exception) when (exception is MagickException or IOException or UnauthorizedAccessException)
        {
            throw new ImageDecodeException(path, exception);
        }
    }

    /// <summary>Размер с учётом поворота из EXIF, то есть такой, каким изображение видит пользователь.</summary>
    public static ImageSize DisplaySize(IMagickImage image)
    {
        var rotated = image.Orientation >= Orientation.LeftTop;
        return rotated
            ? new ImageSize((int)image.Height, (int)image.Width)
            : new ImageSize((int)image.Width, (int)image.Height);
    }

    private static MagickImage Read(Stream stream, bool pixels, MagickFormat format)
    {
        var settings = new MagickReadSettings { FrameIndex = 0, FrameCount = 1, Format = format };
        var image = new MagickImage();
        try
        {
            if (pixels)
            {
                image.Read(stream, settings);
            }
            else
            {
                image.Ping(stream, settings);
            }

            return image;
        }
        catch
        {
            image.Dispose();
            throw;
        }
    }

    private static MagickFormat? FormatFromExtension(string path) =>
        Enum.TryParse<MagickFormat>(Path.GetExtension(path).TrimStart('.'), ignoreCase: true, out var format)
            ? format
            : null;
}
