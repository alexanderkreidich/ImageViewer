using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using ImageViewer.Core.Imaging;

namespace ImageViewer.Desktop.Platform;

/// <summary>
/// Буфер пикселей внутри растра Avalonia. Декодер пишет сразу в него, поэтому в памяти
/// нет второй копии изображения.
/// </summary>
internal sealed class BitmapPixelBuffer : IPixelBuffer
{
    public BitmapPixelBuffer(int width, int height, bool hasAlpha)
    {
        Bitmap = new WriteableBitmap(
            new PixelSize(width, height),
            new Vector(96, 96),
            PixelFormat.Bgra8888,
            hasAlpha ? AlphaFormat.Premul : AlphaFormat.Opaque);

        // Адрес пикселей не меняется, пока растр жив, а до конца декодирования его никто не рисует.
        using var framebuffer = Bitmap.Lock();
        Address = framebuffer.Address;
        Stride = framebuffer.RowBytes;
    }

    public WriteableBitmap Bitmap { get; }

    public int Width => Bitmap.PixelSize.Width;

    public int Height => Bitmap.PixelSize.Height;

    public int Stride { get; }

    public nint Address { get; }

    public void Dispose() => Bitmap.Dispose();
}

internal sealed class BitmapPixelBufferFactory : IPixelBufferFactory
{
    public IPixelBuffer Create(int width, int height, bool hasAlpha) => new BitmapPixelBuffer(width, height, hasAlpha);
}
