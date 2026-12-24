using System.Globalization;
using ImageViewer.Core.Imaging;
using ImageViewer.Core.Navigation;

namespace ImageViewer.Core.Viewing;

/// <summary>Строка в левом верхнем углу: имя, размеры, номер файла и масштаб.</summary>
/// <param name="Details">Например: 14032 × 10062 141.19 MP 41 582 KB.</param>
/// <param name="Position">Например: 47 / 294.</param>
public sealed record InfoLine(string FileName, string Details, string Position, string Scale)
{
    private static readonly NumberFormatInfo Numbers = new() { NumberGroupSeparator = " ", NumberDecimalSeparator = "." };

    /// <param name="size">Размер изображения или null, пока оно не загружено.</param>
    public static InfoLine Create(ImageEntry entry, ImageSize? size, int index, int count, double scale)
    {
        const char gap = '\u2003'; // широкий пробел
        var dimensions = size is { } known ? $"{known.Width} × {known.Height}{gap}{FormatMegapixels(known)}" : "…";
        return new InfoLine(
            entry.FileName,
            $"{dimensions}{gap}{FormatKilobytes(entry.FileSize)}",
            $"{index + 1} / {count}",
            size is null ? "…" : FormatScale(scale));
    }

    public static string FormatMegapixels(ImageSize size) => size.Megapixels.ToString("0.00", Numbers) + " MP";

    public static string FormatKilobytes(long bytes) => Math.Ceiling(bytes / 1024.0).ToString("N0", Numbers) + " KB";

    public static string FormatScale(double scale) =>
        (scale * 100).ToString(scale < 0.01 ? "0.0" : "0", Numbers) + "%";
}
