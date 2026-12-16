namespace ImageViewer.Core.Imaging;

/// <summary>Размер изображения в пикселях.</summary>
public readonly record struct ImageSize(int Width, int Height)
{
    public double Megapixels => (double)Width * Height / 1_000_000;
}

public interface IImageDecoder
{
    /// <summary>Читает размер из заголовка файла, не декодируя пиксели.</summary>
    ImageSize ReadSize(string path);

    /// <summary>Декодирует файл. Поворот из EXIF уже применён.</summary>
    DecodedImage Decode(string path, CancellationToken cancellationToken = default);
}

/// <summary>Файл не удалось прочитать как изображение.</summary>
public sealed class ImageDecodeException(string path, Exception inner)
    : Exception($"Не удалось открыть «{Path.GetFileName(path)}»: {inner.Message}", inner);
