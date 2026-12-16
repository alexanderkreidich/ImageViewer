using System.Collections.Concurrent;
using ImageViewer.Core.Caching;
using ImageViewer.Core.Imaging;

namespace ImageViewer.Tests.Core;

public sealed class ImageCacheTests
{
    private const long ImageBytes = 100 * 100 * 4;

    private readonly FakeDecoder _decoder = new();

    [Fact]
    public async Task PreloadedImageIsNotDecodedAgain()
    {
        using var cache = new ImageCache(_decoder, ImageBytes * 10);
        cache.Preload(["b"]);
        await WaitUntil(() => cache.Statistics.Count == 1);

        using var lease = await cache.GetAsync("b");

        Assert.Equal(1, _decoder.Decoded.Count(path => path == "b"));
        Assert.Equal((1, 0), (cache.Statistics.Hits, cache.Statistics.Misses));
    }

    [Fact]
    public async Task PreloadNeverExceedsMemoryLimit()
    {
        using var cache = new ImageCache(_decoder, (ImageBytes * 3) + 1);
        using var current = await cache.GetAsync("a");

        cache.Preload(["b", "c", "d", "e"]);
        await WaitUntil(() => cache.Statistics.Count == 3);
        await Task.Delay(100, TestContext.Current.CancellationToken);

        // Место нашлось только для двух самых нужных соседей.
        Assert.Equal(["a", "b", "c"], _decoder.Decoded.Order());
        Assert.Equal(ImageBytes * 3, cache.Statistics.PeakBytes);
    }

    [Fact]
    public async Task EvictsImagesThatAreNoLongerNearby()
    {
        using var cache = new ImageCache(_decoder, ImageBytes * 2);
        cache.Preload(["a", "b"]);
        await WaitUntil(() => cache.Statistics.Count == 2);

        cache.Preload(["c", "d"]);
        await WaitUntil(() => _decoder.Decoded.Contains("d") && cache.Statistics.Count == 2);

        Assert.Equal(2, _decoder.Disposed);
        Assert.Equal(ImageBytes * 2, cache.Statistics.UsedBytes);
    }

    [Fact]
    public async Task ImageLargerThanLimitIsStillShown()
    {
        using var cache = new ImageCache(_decoder, ImageBytes / 2);

        using var lease = await cache.GetAsync("a");

        Assert.Equal(100, lease.Image.Width);
    }

    [Fact]
    public async Task LeasedImageSurvivesEvictionUntilReleased()
    {
        using var cache = new ImageCache(_decoder, ImageBytes);
        var first = await cache.GetAsync("a");
        using var second = await cache.GetAsync("b");
        Assert.Equal(0, _decoder.Disposed);

        cache.Invalidate("a");
        Assert.Equal(0, _decoder.Disposed);

        first.Dispose();
        Assert.Equal(1, _decoder.Disposed);
        Assert.Equal(ImageBytes, cache.Statistics.UsedBytes);
    }

    [Fact]
    public async Task ReturnsUnderLimitWhenPreviousImageLeavesScreen()
    {
        using var cache = new ImageCache(_decoder, ImageBytes);
        var previous = await cache.GetAsync("a");
        using var current = await cache.GetAsync("b");
        Assert.Equal(ImageBytes * 2, cache.Statistics.UsedBytes);

        previous.Dispose();

        Assert.Equal(ImageBytes, cache.Statistics.UsedBytes);
    }

    [Fact]
    public async Task DamagedNeighbourDoesNotStopPreloading()
    {
        using var cache = new ImageCache(_decoder, ImageBytes * 10);

        cache.Preload(["broken", "b"]);
        await WaitUntil(() => cache.Statistics.Count == 1);

        await Assert.ThrowsAsync<InvalidDataException>(() => cache.GetAsync("broken"));
        Assert.Equal(ImageBytes, cache.Statistics.UsedBytes);
    }

    [Fact]
    public async Task LoweringLimitFreesMemory()
    {
        using var cache = new ImageCache(_decoder, ImageBytes * 4);
        cache.Preload(["a", "b", "c", "d"]);
        await WaitUntil(() => cache.Statistics.Count == 4);

        cache.MemoryLimit = ImageBytes * 2;

        await WaitUntil(() => cache.Statistics.UsedBytes == ImageBytes * 2);
    }

    private static async Task WaitUntil(Func<bool> condition)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        while (!condition())
        {
            await Task.Delay(5, timeout.Token);
        }
    }

    private sealed class FakeDecoder : IImageDecoder, IPixelBufferFactory
    {
        private int _disposed;

        public ConcurrentQueue<string> Decoded { get; } = new();

        public int Disposed => _disposed;

        public ImageSize ReadSize(string path) => new(100, 100);

        public DecodedImage Decode(string path, CancellationToken cancellationToken = default)
        {
            if (path == "broken")
            {
                throw new InvalidDataException();
            }

            var image = DecodedImage.Create(Create(100, 100, false), false, this, cancellationToken);
            Decoded.Enqueue(path);
            return image;
        }

        public IPixelBuffer Create(int width, int height, bool hasAlpha) => new FakeBuffer(this, width, height);

        private sealed class FakeBuffer(FakeDecoder owner, int width, int height) : IPixelBuffer
        {
            public int Width => width;

            public int Height => height;

            public int Stride => width * 4;

            public nint Address => 0;

            public void Dispose() => Interlocked.Increment(ref owner._disposed);
        }
    }
}
