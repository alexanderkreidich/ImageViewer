using System.Collections.Frozen;

namespace ImageViewer.Core.Imaging;

/// <summary>Список поддерживаемых растровых форматов.</summary>
public static class ImageFormats
{
    private static readonly FrozenSet<string> Supported = new[]
    {
        ".png", ".jpg", ".jpeg", ".jpe", ".jfif", ".tif", ".tiff", ".heic", ".heif", ".hif", ".avif",
        ".webp", ".bmp", ".dib", ".gif", ".jp2", ".jxl", ".tga", ".psd",
    }.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    public static IReadOnlyCollection<string> Extensions { get; } = [.. Supported.Order(StringComparer.Ordinal)];

    public static bool IsSupported(string path) => Supported.Contains(Path.GetExtension(path));
}
