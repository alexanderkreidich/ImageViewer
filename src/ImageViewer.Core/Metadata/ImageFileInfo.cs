using ImageViewer.Core.Imaging;

namespace ImageViewer.Core.Metadata;

/// <summary>Строка таблицы EXIF.</summary>
public sealed record ExifItem(string Name, string Value);

/// <summary>Разрешение для печати в точках на дюйм.</summary>
public readonly record struct Dpi(double X, double Y);

/// <summary>Всё, что известно о файле изображения без декодирования пикселей.</summary>
public sealed record ImageFileInfo
{
    public required string FilePath { get; init; }

    public required long FileSize { get; init; }

    public required DateTime Modified { get; init; }

    /// <summary>Настоящий формат содержимого. Может не совпадать с расширением.</summary>
    public required string Format { get; init; }

    public required string FormatDescription { get; init; }

    public required string ColorSpace { get; init; }

    /// <summary>Способ сжатия или null, если формат его не сообщает.</summary>
    public string? Compression { get; init; }

    /// <summary>Оценка качества JPEG от 1 до 100.</summary>
    public int? JpegQuality { get; init; }

    public required ImageSize Size { get; init; }

    public required int BitsPerPixel { get; init; }

    public Dpi? Dpi { get; init; }

    public string? Comment { get; init; }

    public string? ColorProfile { get; init; }

    public required IReadOnlyList<ExifItem> Exif { get; init; }
}
