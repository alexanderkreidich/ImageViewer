using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using ImageViewer.Core.Imaging;

namespace ImageViewer.Desktop.Controls;

/// <summary>График распределения яркости по каналам.</summary>
public sealed class HistogramView : Control
{
    public static readonly StyledProperty<Histogram?> HistogramProperty =
        AvaloniaProperty.Register<HistogramView, Histogram?>(nameof(Histogram));

    static HistogramView() => AffectsRender<HistogramView>(HistogramProperty);

    public Histogram? Histogram
    {
        get => GetValue(HistogramProperty);
        set => SetValue(HistogramProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        context.FillRectangle(new SolidColorBrush(Color.Parse("#101012")), new Rect(Bounds.Size), 4);
        if (Histogram is not { } histogram)
        {
            return;
        }

        IReadOnlyList<long>[] channels = [histogram.Luminance, histogram.Red, histogram.Green, histogram.Blue];
        Color[] colors = [Colors.Gray, Colors.Red, Colors.Lime, Colors.DodgerBlue];

        // Чистый чёрный и чистый белый часто дают пик, рядом с которым остальное не видно,
        // поэтому высоту считаем без крайних уровней.
        var peak = channels.Max(channel => channel.Skip(1).SkipLast(1).Max());
        peak = peak > 0 ? peak : channels.Max(channel => channel.Max());
        for (var i = 0; i < channels.Length; i++)
        {
            var fill = new SolidColorBrush(colors[i], i == 0 ? 0.35 : 0.25);
            context.DrawGeometry(fill, new Pen(new SolidColorBrush(colors[i], 0.9)), BuildGraph(channels[i], peak));
        }
    }

    private StreamGeometry BuildGraph(IReadOnlyList<long> bins, long peak)
    {
        var geometry = new StreamGeometry();
        using var graph = geometry.Open();
        var step = Bounds.Width / (bins.Count - 1);
        graph.BeginFigure(new Point(0, Bounds.Height), isFilled: true);
        for (var i = 0; i < bins.Count; i++)
        {
            graph.LineTo(new Point(i * step, Bounds.Height * (1 - Math.Min(1, (double)bins[i] / peak))));
        }

        graph.LineTo(new Point(Bounds.Width, Bounds.Height));
        graph.EndFigure(isClosed: true);
        return geometry;
    }
}
