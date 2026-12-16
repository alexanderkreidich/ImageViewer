namespace ImageViewer.Core.Imaging;

/// <summary>
/// Декодированное изображение: полный растр и пирамида его уменьшенных вдвое копий.
/// Пирамида нужна, чтобы снимок в сотни мегапикселей плавно рисовался в мелком масштабе.
/// </summary>
public sealed class DecodedImage : IDisposable
{
    /// <summary>Пирамида строится, пока длинная сторона уровня больше этого значения.</summary>
    public const int MaxTopLevelSide = 4096;

    private readonly IPixelBuffer[] _levels;

    private DecodedImage(IPixelBuffer[] levels, bool hasAlpha)
    {
        _levels = levels;
        HasAlpha = hasAlpha;
    }

    public int Width => _levels[0].Width;

    public int Height => _levels[0].Height;

    public bool HasAlpha { get; }

    /// <summary>Уровни от полного размера к самому маленькому.</summary>
    public IReadOnlyList<IPixelBuffer> Levels => _levels;

    /// <summary>Сколько памяти занимают все уровни.</summary>
    public long ByteSize => _levels.Sum(level => (long)level.Stride * level.Height);

    /// <summary>
    /// Строит пирамиду поверх готового растра и забирает его во владение:
    /// при ошибке или отмене все буферы освобождаются.
    /// </summary>
    public static DecodedImage Create(
        IPixelBuffer full, bool hasAlpha, IPixelBufferFactory buffers, CancellationToken cancellationToken = default)
    {
        List<IPixelBuffer> levels = [full];
        try
        {
            while (Math.Max(levels[^1].Width, levels[^1].Height) > MaxTopLevelSide)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var source = levels[^1];
                var half = buffers.Create(HalfSide(source.Width), HalfSide(source.Height), hasAlpha);
                levels.Add(half);
                PixelOperations.Halve(source, half);
            }

            return new DecodedImage([.. levels], hasAlpha);
        }
        catch
        {
            levels.ForEach(level => level.Dispose());
            throw;
        }
    }

    /// <summary>Сколько памяти займёт изображение такого размера вместе с пирамидой.</summary>
    public static long EstimateBytes(ImageSize size)
    {
        var (width, height) = size;
        var total = 4L * width * height;
        while (Math.Max(width, height) > MaxTopLevelSide)
        {
            width = HalfSide(width);
            height = HalfSide(height);
            total += 4L * width * height;
        }

        return total;
    }

    /// <summary>Индекс самого маленького уровня, которого хватает для масштаба без потери чёткости.</summary>
    public int SelectLevel(double scale)
    {
        var level = 0;
        while (level + 1 < _levels.Length && scale * (2 << level) <= 1)
        {
            level++;
        }

        return level;
    }

    public Histogram ComputeHistogram() => PixelOperations.ComputeHistogram(_levels[0]);

    public void Dispose()
    {
        foreach (var level in _levels)
        {
            level.Dispose();
        }
    }

    private static int HalfSide(int side) => Math.Max(1, side / 2);
}
