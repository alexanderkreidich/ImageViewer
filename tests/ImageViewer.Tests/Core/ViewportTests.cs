using ImageViewer.Core.Imaging;
using ImageViewer.Core.Viewing;

namespace ImageViewer.Tests.Core;

public sealed class ViewportTests
{
    [Theory]
    [InlineData(800, 600, 1)] // помещается — показываем 100 %
    [InlineData(4000, 1000, 0.25)] // не помещается — вписываем
    [InlineData(1000, 4000, 0.2)]
    public void AutoModeShowsActualSizeOrFits(int width, int height, double scale)
    {
        var viewport = Create(width, height);

        Assert.Equal(scale, viewport.Scale, 6);
        Assert.Equal((0.5, 0.5), (Math.Round(viewport.Center.X, 2), Math.Round(viewport.Center.Y, 2)));
    }

    [Theory]
    [InlineData(ZoomMode.Fit, 4)]
    [InlineData(ZoomMode.FitWidth, 5)]
    [InlineData(ZoomMode.FitHeight, 4)]
    [InlineData(ZoomMode.ActualSize, 1)]
    public void ModesChooseScaleForSmallImage(ZoomMode mode, double scale)
    {
        var viewport = Create(200, 200);

        viewport.SetMode(mode);

        Assert.Equal(scale, viewport.Scale, 6);
    }

    [Fact]
    public void ZoomKeepsPointUnderCursor()
    {
        var viewport = Create(4000, 3000);
        viewport.SetScale(1);
        var before = PointAt(viewport, 300, 200);

        viewport.ZoomAt(2, 300, 200);

        var after = PointAt(viewport, 300, 200);
        Assert.Equal(before.X, after.X, 0);
        Assert.Equal(before.Y, after.Y, 0);
        Assert.Equal(2, viewport.Scale);
    }

    [Fact]
    public void PanStopsAtImageEdges()
    {
        var viewport = Create(2000, 400);
        viewport.SetScale(1);

        viewport.Pan(5000, 5000);
        Assert.Equal((0, 200), (viewport.OffsetX, viewport.OffsetY));
        viewport.Pan(-5000, 0);
        Assert.Equal(-1000, viewport.OffsetX);
    }

    [Fact]
    public void RotationSwapsSidesAndFitsAgain()
    {
        var viewport = Create(4000, 1000);

        viewport.Rotate(clockwise: true);
        Assert.Equal(new ImageSize(1000, 4000), viewport.Image);
        Assert.Equal(0.2, viewport.Scale, 6);

        viewport.Rotate(clockwise: false);
        Assert.Equal(0, viewport.Rotation);
        Assert.Equal(0.25, viewport.Scale, 6);
    }

    [Fact]
    public void ResizeRefitsButKeepsManualScale()
    {
        var viewport = Create(4000, 1000);
        viewport.Resize(2000, 800);
        Assert.Equal(0.5, viewport.Scale, 6);

        viewport.SetScale(3);
        viewport.Resize(1000, 800);
        Assert.Equal(3, viewport.Scale, 6);
        Assert.Equal(0.5, viewport.Center.X, 2);
    }

    [Fact]
    public void PositionRestoredBeforeWindowHasSizeIsKept()
    {
        var viewport = new Viewport();
        viewport.SetImage(new ImageSize(4000, 4000), ZoomMode.Auto);
        viewport.Restore(ZoomMode.Custom, scale: 2, centerX: 0.25, centerY: 0.75, rotation: 0);

        viewport.Resize(1000, 800);

        Assert.Equal(2, viewport.Scale);
        Assert.Equal(0.25, viewport.Center.X, 3);
        Assert.Equal(0.75, viewport.Center.Y, 3);
    }

    [Fact]
    public void ScaleIsLimited()
    {
        var viewport = Create(100, 100);

        viewport.ZoomAt(1e9, 0, 0);
        Assert.Equal(Viewport.MaxScale, viewport.Scale);
        viewport.ZoomAt(1e-9, 0, 0);
        Assert.Equal(Viewport.MinScale, viewport.Scale);
    }

    private static Viewport Create(int width, int height)
    {
        var viewport = new Viewport();
        viewport.Resize(1000, 800);
        viewport.SetImage(new ImageSize(width, height), ZoomMode.Auto);
        return viewport;
    }

    private static (double X, double Y) PointAt(Viewport viewport, double x, double y) =>
        ((x - viewport.OffsetX) / viewport.Scale, (y - viewport.OffsetY) / viewport.Scale);
}
