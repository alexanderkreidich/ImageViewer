using ImageViewer.Core.Imaging;
using ImageViewer.Core.Navigation;
using ImageViewer.Core.Storage;
using ImageViewer.Core.Viewing;

namespace ImageViewer.Tests.Core;

public sealed class ViewerEngineTests : IDisposable
{
    private readonly TestImages _images = new();
    private readonly ViewerEngine _engine = new(new MagickImageDecoder(), new ViewerSettings());

    public ViewerEngineTests() => _engine.Viewport.Resize(1000, 800);

    public void Dispose()
    {
        _engine.Dispose();
        _images.Dispose();
    }

    [Fact]
    public async Task NextImageResetsZoomToActualSizeOrFit()
    {
        await _engine.OpenAsync(_images.Add("1.png", 400, 300));
        _images.Add("2.png", 2000, 400);
        await _engine.RefreshAsync();
        _engine.Viewport.SetScale(5);

        await _engine.NavigateAsync(NavigationTarget.Next);
        Assert.Equal(0.5, _engine.Viewport.Scale, 6);

        _engine.Viewport.SetScale(5);
        await _engine.NavigateAsync(NavigationTarget.Previous);
        Assert.Equal(1, _engine.Viewport.Scale, 6);
    }

    [Fact]
    public async Task InfoLineDescribesCurrentImage()
    {
        _images.Add("1.png");
        var path = _images.Add("2.png", 2000, 400);

        await _engine.OpenAsync(path);

        var kilobytes = Math.Ceiling(new FileInfo(path).Length / 1024.0);
        Assert.Equal(new InfoLine("2.png", $"2000 × 400\u20030.80 MP\u2003{kilobytes} KB", "2 / 2", "50%"), _engine.Info);
    }

    [Fact]
    public async Task DamagedFileShowsErrorAndDoesNotBlockNavigation()
    {
        _images.Add("1.png");
        _images.AddText("2.png", "мусор");
        _images.Add("3.png");
        await _engine.OpenAsync(_images.PathOf("1.png"));

        await _engine.NavigateAsync(NavigationTarget.Next);
        Assert.Null(_engine.Image);
        Assert.Contains("2.png", _engine.Error);

        await _engine.NavigateAsync(NavigationTarget.Next);
        Assert.NotNull(_engine.Image);
        Assert.Null(_engine.Error);
    }

    [Fact]
    public async Task RenameKeepsImageAndZoom()
    {
        await _engine.OpenAsync(_images.Add("1.png"));
        _engine.Viewport.SetScale(3);
        var image = _engine.Image;

        _engine.RenameCurrent("новое имя");

        Assert.True(_engine.IsLoaded);
        Assert.Same(image, _engine.Image);
        Assert.Equal(3, _engine.Viewport.Scale);
        Assert.Equal("новое имя.png", _engine.Info!.FileName);
        Assert.NotNull(await _engine.ComputeHistogramAsync());
        Assert.Equal(1, _engine.CacheStatistics.Misses);
    }

    [Fact]
    public async Task DeletingAllFilesLeavesEmptyViewer()
    {
        _images.Add("1.png");
        await _engine.OpenAsync(_images.Add("2.png"));

        await _engine.DeleteCurrentAsync(new PermanentFileRemover());
        Assert.Equal("1.png", _engine.Current!.FileName);
        Assert.True(_engine.IsLoaded);

        await _engine.DeleteCurrentAsync(new PermanentFileRemover());
        Assert.Null(_engine.Image);
        Assert.Null(_engine.Info);
        Assert.StartsWith("В папке нет изображений", _engine.EmptyText);
    }

    [Fact]
    public async Task StateFileRestoresImageAndPosition()
    {
        _images.Add("1.png", 3000, 2000);
        await _engine.OpenAsync(_images.Add("2.png", 3000, 2000));
        _engine.Viewport.Rotate(clockwise: true);
        _engine.Viewport.ZoomAt(4, 100, 700);
        var saved = _engine.CaptureState()!;
        var file = _images.PathOf("work" + ViewerState.FileExtension);
        JsonFile.Save(file, saved);

        using var other = new ViewerEngine(new MagickImageDecoder(), new ViewerSettings());
        other.Viewport.Resize(1000, 800);
        await other.RestoreAsync(JsonFile.Load<ViewerState>(file));

        Assert.Equal("2.png", other.Current!.FileName);
        Assert.Equal(90, other.Viewport.Rotation);
        Assert.Equal(_engine.Viewport.Scale, other.Viewport.Scale, 6);
        Assert.Equal(_engine.Viewport.OffsetX, other.Viewport.OffsetX, 0);
        Assert.Equal(_engine.Viewport.OffsetY, other.Viewport.OffsetY, 0);
    }

    [Fact]
    public async Task RefreshKeepsPosition()
    {
        await _engine.OpenAsync(_images.Add("1.png", 3000, 2000));
        _engine.Viewport.SetScale(2);

        await _engine.RefreshAsync();

        Assert.Equal(2, _engine.Viewport.Scale, 6);
    }

    [Fact]
    public async Task NeighboursAreLoadedInAdvance()
    {
        foreach (var name in new[] { "1.png", "2.png", "3.png", "4.png", "5.png" })
        {
            _images.Add(name);
        }

        await _engine.OpenAsync(_images.PathOf("1.png"));
        while (_engine.CacheStatistics.Count < 3)
        {
            await Task.Delay(5, TestContext.Current.CancellationToken);
        }

        await _engine.NavigateAsync(NavigationTarget.Next);

        Assert.Equal((1, 1), (_engine.CacheStatistics.Hits, _engine.CacheStatistics.Misses));
    }
}
