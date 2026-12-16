using ImageViewer.Core.Imaging;

namespace ImageViewer.Core.Caching;

/// <summary>Показатели кэша для панели сведений и замеров.</summary>
public readonly record struct CacheStatistics(int Count, long UsedBytes, long LimitBytes, long PeakBytes, int Hits, int Misses);

/// <summary>
/// Право пользоваться изображением из кэша. Пока аренда не освобождена, кэш не выгрузит изображение.
/// </summary>
public sealed class ImageLease : IDisposable
{
    private Action? _release;

    internal ImageLease(DecodedImage image, Action release)
    {
        Image = image;
        _release = release;
    }

    public DecodedImage Image { get; }

    public void Dispose() => Interlocked.Exchange(ref _release, null)?.Invoke();
}

/// <summary>
/// Кэш декодированных изображений с предварительной загрузкой соседних файлов.
/// </summary>
/// <remarks>
/// Размер изображения известен из заголовка ещё до декодирования, поэтому место резервируется заранее
/// и предзагрузка никогда не выходит за лимит. Превысить его может только файл, который пользователь
/// открыл сам: показать его нужно в любом случае.
/// </remarks>
public sealed class ImageCache(IImageDecoder decoder, long memoryLimit) : IDisposable
{
    private readonly Lock _gate = new();
    private readonly Dictionary<string, Entry> _entries = [];
    private readonly HashSet<string> _skipped = [];

    private IReadOnlyList<string> _window = [];
    private long _memoryLimit = memoryLimit;
    private long _usedBytes;
    private long _peakBytes;
    private long _clock;
    private int _hits;
    private int _misses;
    private int _foregroundLoads;
    private bool _preloading;
    private bool _disposed;

    public long MemoryLimit
    {
        get => _memoryLimit;
        set
        {
            lock (_gate)
            {
                _memoryLimit = value;
                MakeRoom(0, int.MinValue);
                StartPreloading();
            }
        }
    }

    public CacheStatistics Statistics
    {
        get
        {
            lock (_gate)
            {
                return new CacheStatistics(
                    _entries.Values.Count(entry => entry.Image is not null),
                    _usedBytes, _memoryLimit, _peakBytes, _hits, _misses);
            }
        }
    }

    /// <summary>Возвращает изображение из кэша или декодирует его вне очереди.</summary>
    public async Task<ImageLease> GetAsync(string path)
    {
        Entry entry;
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_entries.TryGetValue(path, out var existing))
            {
                entry = existing;
                entry.Leases++;
                _hits++;
            }
            else
            {
                _misses++;
                _foregroundLoads++;
                entry = StartLoad(path, leases: 1);
                _ = entry.Loading.ContinueWith(_ => FinishForegroundLoad(), TaskScheduler.Default);
            }

            entry.LastUse = ++_clock;
        }

        try
        {
            var image = await entry.Loading.ConfigureAwait(false);
            return new ImageLease(image, () => Release(entry));
        }
        catch
        {
            Release(entry);
            throw;
        }
    }

    /// <summary>
    /// Задаёт файлы, которые нужно держать наготове, от самых нужных к менее нужным.
    /// Загрузки, ставшие ненужными, отменяются.
    /// </summary>
    public void Preload(IReadOnlyList<string> paths)
    {
        lock (_gate)
        {
            _window = paths;
            _skipped.Clear();
            foreach (var entry in _entries.Values
                .Where(entry => entry is { Image: null, Leases: 0 } && !paths.Contains(entry.Path)).ToList())
            {
                Remove(entry);
            }

            StartPreloading();
        }
    }

    /// <summary>Сохраняет загруженное изображение под новым именем файла.</summary>
    public void Rename(string oldPath, string newPath)
    {
        lock (_gate)
        {
            if (!_entries.TryGetValue(oldPath, out var entry))
            {
                return;
            }

            if (entry.Image is null)
            {
                Remove(entry);
                return;
            }

            _entries.Remove(oldPath);
            entry.Path = newPath;
            _entries[newPath] = entry;
        }
    }

    /// <summary>Забывает удалённый файл.</summary>
    public void Invalidate(string path)
    {
        lock (_gate)
        {
            if (_entries.TryGetValue(path, out var entry))
            {
                Remove(entry);
            }
        }
    }

    /// <summary>Забывает все файлы.</summary>
    public void Clear()
    {
        lock (_gate)
        {
            _window = [];
            _entries.Values.ToList().ForEach(Remove);
        }
    }

    public void Dispose()
    {
        Clear();
        _disposed = true;
    }

    private Entry StartLoad(string path, int leases)
    {
        var entry = new Entry(path) { Leases = leases };
        _entries.Add(path, entry);
        entry.Loading = Task.Run(() => Load(entry));
        return entry;
    }

    private DecodedImage Load(Entry entry)
    {
        try
        {
            Reserve(entry, DecodedImage.EstimateBytes(decoder.ReadSize(entry.Path)));
            var image = decoder.Decode(entry.Path, entry.Cancellation.Token);
            lock (_gate)
            {
                entry.Image = image;
                SetBytes(entry, image.ByteSize);
                FreeIfUnused(entry);
            }

            return image;
        }
        catch
        {
            lock (_gate)
            {
                Remove(entry);
                SetBytes(entry, 0);
            }

            throw;
        }
    }

    /// <summary>Занимает место под изображение. Предзагрузка без места отменяется.</summary>
    private void Reserve(Entry entry, long bytes)
    {
        lock (_gate)
        {
            entry.Cancellation.Token.ThrowIfCancellationRequested();
            var isForeground = entry.Leases > 0;
            if (!MakeRoom(bytes, isForeground ? int.MinValue : Rank(entry)) && !isForeground)
            {
                throw new OperationCanceledException("Недостаточно места в кэше.");
            }

            SetBytes(entry, bytes);
        }
    }

    /// <summary>
    /// Выгружает изображения, которые менее нужны, чем <paramref name="rank"/>, пока не освободится место.
    /// </summary>
    private bool MakeRoom(long bytes, int rank)
    {
        while (_entries.Values.Sum(entry => entry.Bytes) + bytes > _memoryLimit)
        {
            var victim = _entries.Values
                .Where(entry => entry is { Leases: 0, Bytes: > 0 } && Rank(entry) > rank)
                .OrderByDescending(Rank).ThenBy(entry => entry.LastUse)
                .FirstOrDefault();
            if (victim is null)
            {
                return false;
            }

            Remove(victim);
        }

        return true;
    }

    /// <summary>Место файла в очереди предзагрузки. Файлы вне очереди нужны меньше всего.</summary>
    private int Rank(Entry entry)
    {
        for (var i = 0; i < _window.Count; i++)
        {
            if (_window[i] == entry.Path)
            {
                return i;
            }
        }

        return int.MaxValue;
    }

    private void StartPreloading()
    {
        // Пока пользователь ждёт картинку, процессор и память нужны ей, а не соседям.
        if (_preloading || _foregroundLoads > 0 || NextToPreload() is null)
        {
            return;
        }

        _preloading = true;
        _ = Task.Run(PreloadAsync);
    }

    private async Task PreloadAsync()
    {
        while (true)
        {
            Entry entry;
            lock (_gate)
            {
                if (_foregroundLoads > 0 || NextToPreload() is not { } path)
                {
                    _preloading = false;
                    return;
                }

                entry = StartLoad(path, leases: 0);
            }

            try
            {
                await entry.Loading.ConfigureAwait(false);
            }
            catch (Exception)
            {
                // Битый файл или нехватка места: об ошибке сообщим, когда пользователь откроет файл сам.
                lock (_gate)
                {
                    _skipped.Add(entry.Path);
                }
            }
        }
    }

    private string? NextToPreload() =>
        _window.FirstOrDefault(path => !_entries.ContainsKey(path) && !_skipped.Contains(path));

    private void FinishForegroundLoad()
    {
        lock (_gate)
        {
            _foregroundLoads--;
            StartPreloading();
        }
    }

    private void Release(Entry entry)
    {
        lock (_gate)
        {
            entry.Leases--;
            FreeIfUnused(entry);

            // Пока изображение было на экране, выгрузить его было нельзя, и лимит мог быть превышен.
            MakeRoom(0, int.MinValue);
        }
    }

    private void Remove(Entry entry)
    {
        if (entry.Removed)
        {
            return;
        }

        entry.Removed = true;
        _entries.Remove(entry.Path);
        entry.Cancellation.Cancel();
        FreeIfUnused(entry);
    }

    private void FreeIfUnused(Entry entry)
    {
        if (entry is { Removed: true, Leases: 0, Image: not null })
        {
            entry.Image.Dispose();
            entry.Image = null;
            SetBytes(entry, 0);
        }
    }

    private void SetBytes(Entry entry, long bytes)
    {
        _usedBytes += bytes - entry.Bytes;
        _peakBytes = Math.Max(_peakBytes, _usedBytes);
        entry.Bytes = bytes;
    }

    private sealed class Entry(string path)
    {
        public string Path { get; set; } = path;

        public CancellationTokenSource Cancellation { get; } = new();

        public Task<DecodedImage> Loading { get; set; } = null!;

        public DecodedImage? Image { get; set; }

        public long Bytes { get; set; }

        public int Leases { get; set; }

        public long LastUse { get; set; }

        public bool Removed { get; set; }
    }
}
