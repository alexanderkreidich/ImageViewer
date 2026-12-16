namespace ImageViewer.Core.Imaging;

/// <summary>Параллельные операции над буферами BGRA.</summary>
internal static unsafe class PixelOperations
{
    /// <summary>Уменьшает растр вдвое, усредняя блоки 2×2.</summary>
    public static void Halve(IPixelBuffer source, IPixelBuffer target)
    {
        var sourceBase = source.Address;
        var targetBase = target.Address;
        int sourceStride = source.Stride, targetStride = target.Stride, width = target.Width;

        // У растра шириной или высотой в один пиксель нет соседа, поэтому берём тот же пиксель.
        var right = source.Width > 1 ? 4 : 0;
        var below = source.Height > 1 ? sourceStride : 0;

        Parallel.For(0, target.Height, y =>
        {
            var top = (byte*)sourceBase + ((long)y * 2 * sourceStride);
            var bottom = top + below;
            var output = (byte*)targetBase + ((long)y * targetStride);
            for (var x = 0; x < width; x++)
            {
                for (var channel = 0; channel < 4; channel++)
                {
                    output[channel] = (byte)((top[channel] + top[channel + right]
                        + bottom[channel] + bottom[channel + right] + 2) >> 2);
                }

                top += 8;
                bottom += 8;
                output += 4;
            }
        });
    }

    public static Histogram ComputeHistogram(IPixelBuffer pixels)
    {
        const int bins = Histogram.BinCount;
        var total = new long[bins * 4];
        var address = pixels.Address;
        int stride = pixels.Stride, width = pixels.Width;

        Parallel.For(0, pixels.Height, () => new long[bins * 4], (y, _, local) =>
        {
            var pixel = (byte*)address + ((long)y * stride);
            for (var x = 0; x < width; x++, pixel += 4)
            {
                int blue = pixel[0], green = pixel[1], red = pixel[2], alpha = pixel[3];
                if (alpha == 0)
                {
                    continue;
                }

                if (alpha < 255)
                {
                    blue = Math.Min(255, blue * 255 / alpha);
                    green = Math.Min(255, green * 255 / alpha);
                    red = Math.Min(255, red * 255 / alpha);
                }

                local[red]++;
                local[bins + green]++;
                local[(bins * 2) + blue]++;
                local[(bins * 3) + (((red * 299) + (green * 587) + (blue * 114) + 500) / 1000)]++;
            }

            return local;
        }, local =>
        {
            lock (total)
            {
                for (var i = 0; i < total.Length; i++)
                {
                    total[i] += local[i];
                }
            }
        });

        return new Histogram(
            total[..bins], total[bins..(bins * 2)], total[(bins * 2)..(bins * 3)], total[(bins * 3)..]);
    }
}
