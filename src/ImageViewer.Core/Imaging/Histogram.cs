namespace ImageViewer.Core.Imaging;

/// <summary>Распределение яркости по 256 уровням для каждого канала.</summary>
public sealed record Histogram(
    IReadOnlyList<long> Red,
    IReadOnlyList<long> Green,
    IReadOnlyList<long> Blue,
    IReadOnlyList<long> Luminance)
{
    public const int BinCount = 256;

    /// <summary>Средняя яркость от 0 до 255.</summary>
    public double MeanLuminance
    {
        get
        {
            var count = Luminance.Sum();
            return count == 0 ? 0 : Luminance.Select((value, bin) => (double)value * bin).Sum() / count;
        }
    }
}
