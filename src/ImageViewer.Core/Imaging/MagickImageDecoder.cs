using ImageMagick;

namespace ImageViewer.Core.Imaging;

/// <summary>Декодер на основе ImageMagick: PNG, JPEG, TIFF, HEIF, WebP, AVIF и другие форматы.</summary>
public sealed class MagickImageDecoder(IPixelBufferFactory buffers) : IImageDecoder
{
    public MagickImageDecoder()
        : this(new NativePixelBufferFactory())
    {
    }

    public ImageSize ReadSize(string path)
    {
        using var image = MagickFile.Open(path, pixels: false);
        return MagickFile.DisplaySize(image);
    }

    public DecodedImage Decode(string path, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var image = MagickFile.Open(path, pixels: true);
        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            image.AutoOrient();
            ConvertToSrgb(image);
            cancellationToken.ThrowIfCancellationRequested();

            var full = buffers.Create((int)image.Width, (int)image.Height, image.HasAlpha);
            try
            {
                CopyPixels(image, full);
            }
            catch
            {
                full.Dispose();
                throw;
            }

            return DecodedImage.Create(full, image.HasAlpha, buffers, cancellationToken);
        }
        catch (MagickException exception)
        {
            throw new ImageDecodeException(path, exception);
        }
    }

    /// <summary>Приводит цвета к sRGB: профиль Display P3 у iPhone, CMYK в JPEG из типографии и т. п.</summary>
    private static void ConvertToSrgb(MagickImage image)
    {
        var profile = image.GetColorProfile();
        if (profile is not null && profile.Description?.Contains("sRGB", StringComparison.OrdinalIgnoreCase) != true)
        {
            image.TransformColorSpace(ColorProfiles.SRGB);
        }

        if (image.ColorSpace is not (ColorSpace.sRGB or ColorSpace.Gray))
        {
            image.ColorSpace = ColorSpace.sRGB;
        }
    }

    private static unsafe void CopyPixels(MagickImage image, IPixelBuffer target)
    {
        using var pixels = image.GetPixelsUnsafe();
        var source = pixels.GetAreaPointer(0, 0, image.Width, image.Height);
        var channels = (int)pixels.Channels;
        var red = ChannelOffset(PixelChannel.Red) ?? 0;

        // У изображения в оттенках серого есть только один цветовой канал.
        var green = ChannelOffset(PixelChannel.Green) ?? red;
        var blue = ChannelOffset(PixelChannel.Blue) ?? red;
        var alpha = image.HasAlpha ? ChannelOffset(PixelChannel.Alpha) : null;

        var targetBase = target.Address;
        int width = target.Width, stride = target.Stride;
        Parallel.For(0, target.Height, y =>
        {
            var input = (byte*)source + ((long)y * width * channels);
            var output = (byte*)targetBase + ((long)y * stride);
            for (var x = 0; x < width; x++, input += channels, output += 4)
            {
                var opacity = alpha is { } offset ? input[offset] : (byte)255;
                output[0] = Premultiply(input[blue], opacity);
                output[1] = Premultiply(input[green], opacity);
                output[2] = Premultiply(input[red], opacity);
                output[3] = opacity;
            }
        });

        int? ChannelOffset(PixelChannel channel) => (int?)pixels.GetChannelIndex(channel);
    }

    private static byte Premultiply(byte value, byte alpha) =>
        alpha == 255 ? value : (byte)(((value * alpha) + 127) / 255);
}
