using System.Globalization;
using ImageViewer.Core.Imaging;
using ImageViewer.Core.Navigation;

namespace ImageViewer.Core.Viewing;

/// <summary>Строка в левом верхнем углу: имя, размеры, номер файла и масштаб.</summary>
public static class InfoLine
{
    private static readonly NumberFormatInfo Numbers = new() { NumberGroupSeparator = " ", NumberDecimalSeparator = "." };

    /// <summary>Например: img.jpg  ( 14032 x 10062 = 141.19 MP  ,  41 582 KB )  [ 47 / 294 ]   15%.</summary>
    /// <param name="size">Размер изображения или null, пока оно не загружено.</param>
    public static string Format(ImageEntry entry, ImageSize? size, int index, int count, double scale)
    {
        var dimensions = size is { } known ? $"{known.Width} x {known.Height} = {FormatMegapixels(known)}" : "…";
        var zoom = size is null ? "" : $"   {FormatScale(scale)}";
        return $"{entry.FileName}  ( {dimensions}  ,  {FormatKilobytes(entry.FileSize)} )  [ {index + 1} / {count} ]{zoom}";
    }

    public static string FormatMegapixels(ImageSize size) => size.Megapixels.ToString("0.00", Numbers) + " MP";

    public static string FormatKilobytes(long bytes) => Math.Ceiling(bytes / 1024.0).ToString("N0", Numbers) + " KB";

    public static string FormatScale(double scale) =>
        (scale * 100).ToString(scale < 0.01 ? "0.0" : "0", Numbers) + "%";
}
