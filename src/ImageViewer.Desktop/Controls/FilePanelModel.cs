using System.Globalization;
using ImageViewer.Core.Imaging;
using ImageViewer.Core.Metadata;
using ImageViewer.Core.Viewing;

namespace ImageViewer.Desktop.Controls;

/// <summary>Сведения о файле, подготовленные для показа на панели.</summary>
public sealed record FilePanelModel(ImageFileInfo Info, Histogram? Histogram, string Position)
{
    private static readonly CultureInfo Culture = CultureInfo.InvariantCulture;

    public string FileName => Path.GetFileName(Info.FilePath);

    public string DirectoryPath => Path.GetDirectoryName(Info.FilePath) ?? "";

    public string Type
    {
        get
        {
            var quality = Info.JpegQuality is { } value ? $", качество ≈ {value}" : "";
            return $"{Info.Format} — {Info.FormatDescription}, {Info.ColorSpace}{quality}";
        }
    }

    public string FileSize => Info.FileSize < 1024 * 1024
        ? InfoLine.FormatKilobytes(Info.FileSize)
        : $"{(Info.FileSize / 1024.0 / 1024).ToString("0.00", Culture)} MB ({InfoLine.FormatKilobytes(Info.FileSize)})";

    public string Modified => Info.Modified.ToString("yyyy-MM-dd HH:mm:ss", Culture);

    public string Dimensions =>
        $"{Info.Size.Width} x {Info.Size.Height} ({InfoLine.FormatMegapixels(Info.Size)})  {Info.BitsPerPixel} bit";

    public string Print => Info.Dpi is { } dpi
        ? string.Create(Culture, $"{Info.Size.Width / dpi.X:0.00} x {Info.Size.Height / dpi.Y:0.00} дюйма,  DPI: {dpi.X:0} x {dpi.Y:0}")
        : "DPI в файле не указан";

    public string ColorProfile => Info.ColorProfile ?? "нет";

    public IReadOnlyList<ExifItem> Exif => Info.Exif;

    public bool HasNoExif => Info.Exif.Count == 0;

    public string Comment => Info.Comment ?? "В файле нет комментария.";

    public string Brightness => Histogram is null
        ? ""
        : $"Средняя яркость: {Histogram.MeanLuminance.ToString("0", Culture)} из 255";
}
