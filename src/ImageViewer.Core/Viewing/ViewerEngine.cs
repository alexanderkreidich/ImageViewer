using ImageViewer.Core.Caching;
using ImageViewer.Core.Commands;
using ImageViewer.Core.Imaging;
using ImageViewer.Core.Navigation;
using ImageViewer.Core.Storage;

namespace ImageViewer.Core.Viewing;

/// <summary>
/// Логика просмотрщика без графического интерфейса: открывает папку, листает её, загружает изображения
/// и управляет их положением. Методы нужно вызывать из одного потока.
/// </summary>
public sealed class ViewerEngine : IDisposable
{
    private readonly ImageCache _cache;

    private ViewerSettings _settings;
    private ImageFolder? _folder;
    private ImageLease? _lease;
    private ImageEntry? _displayed;
    private ViewerState? _pendingState;
    private Task _loading = Task.CompletedTask;
    private bool _movingBackward;

    public ViewerEngine(IImageDecoder decoder, ViewerSettings settings)
    {
        _settings = settings;
        _cache = new ImageCache(decoder, settings.MemoryLimitBytes);
        Viewport.Changed += (_, _) => Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Изменилось то, что нужно перерисовать: масштаб, текущий файл или список файлов.</summary>
    public event EventHandler? Changed;

    /// <summary>На экране другое изображение или сообщение об ошибке.</summary>
    public event EventHandler? ImageChanged;

    public Viewport Viewport { get; } = new();

    public ImageEntry? Current => _folder?.Current;

    public int CurrentIndex => _folder?.CurrentIndex ?? -1;

    public int Count => _folder?.Items.Count ?? 0;

    /// <summary>Изображение на экране. Пока грузится следующее, здесь остаётся предыдущее.</summary>
    public DecodedImage? Image => _lease?.Image;

    /// <summary>Почему не открылся текущий файл.</summary>
    public string? Error { get; private set; }

    /// <summary>Текущий файл показан на экране.</summary>
    public bool IsLoaded => Image is not null && _displayed == Current;

    public CacheStatistics CacheStatistics => _cache.Statistics;

    public ViewerSettings Settings
    {
        get => _settings;
        set
        {
            _settings = value;
            _cache.MemoryLimit = value.MemoryLimitBytes;
            if (_folder is not null && (_folder.Sort, _folder.Descending) != (value.Sort, value.SortDescending))
            {
                _folder.SortBy(value.Sort, value.SortDescending);
            }

            _cache.Preload(PreloadQueue());
            OnChanged();
        }
    }

    /// <summary>Сведения о текущем файле или null, если его нет.</summary>
    public InfoLine? Info => Current is { } current
        ? InfoLine.Create(
            current, IsLoaded ? new ImageSize(Image!.Width, Image.Height) : null, CurrentIndex, Count, Viewport.Scale)
        : null;

    /// <summary>Почему нет текущего файла.</summary>
    public string EmptyText =>
        _folder is null ? "Изображение не открыто" : $"В папке нет изображений: {_folder.DirectoryPath}";

    /// <summary>Открывает файл и его папку или папку целиком.</summary>
    public Task OpenAsync(string path) => OpenAsync(path, state: null);

    /// <summary>Восстанавливает сохранённое состояние.</summary>
    public Task RestoreAsync(ViewerState state)
    {
        _settings = _settings with { Sort = state.Sort, SortDescending = state.SortDescending };
        return OpenAsync(state.FilePath, state);
    }

    /// <summary>Описывает, что сейчас на экране, или возвращает null, если ничего не открыто.</summary>
    public ViewerState? CaptureState() => Current is not { } current ? null : new ViewerState
    {
        FilePath = current.FilePath,
        Sort = _folder!.Sort,
        SortDescending = _folder.Descending,
        ZoomMode = Viewport.Mode,
        Scale = Viewport.Scale,
        CenterX = Viewport.Center.X,
        CenterY = Viewport.Center.Y,
        Rotation = Viewport.Rotation,
    };

    /// <summary>Выполняет команду, которой не нужен графический интерфейс. Для остальных возвращает false.</summary>
    public async Task<bool> ExecuteAsync(ViewerCommand command)
    {
        switch (command)
        {
            case NavigateCommand navigate:
                await NavigateAsync(navigate.Target);
                return true;
            case ZoomModeCommand zoom:
                Viewport.SetMode(zoom.Mode);
                return true;
            case ScaleCommand scale:
                Viewport.SetScale(scale.Scale);
                return true;
            case ZoomStepCommand step:
                Viewport.ZoomAt(step.Factor, Viewport.ViewWidth / 2, Viewport.ViewHeight / 2);
                return true;
            case PanCommand pan:
                Viewport.Pan(pan.X * Viewport.ViewWidth, pan.Y * Viewport.ViewHeight);
                return true;
            case RotateCommand rotate:
                Viewport.Rotate(rotate.Clockwise);
                return true;
            default:
                return false;
        }
    }

    /// <summary>Переходит к другому файлу. Возвращает false, если двигаться некуда.</summary>
    public async Task<bool> NavigateAsync(NavigationTarget target)
    {
        if (_folder?.Move(target, _settings.WrapAround) != true)
        {
            return false;
        }

        _movingBackward = target is NavigationTarget.Previous or NavigationTarget.Last;
        _pendingState = null;
        await ShowCurrentAsync();
        return true;
    }

    /// <summary>Переименовывает текущий файл. Изображение на экране и его положение не меняются.</summary>
    public void RenameCurrent(string newName)
    {
        var old = Current ?? throw new InvalidOperationException("Нет открытого изображения.");
        var renamed = _folder!.RenameCurrent(newName);
        _cache.Rename(old.FilePath, renamed.FilePath);
        if (_displayed == old)
        {
            _displayed = renamed;
        }

        _cache.Preload(PreloadQueue());
        OnChanged();
    }

    public Task DeleteCurrentAsync(IFileRemover remover)
    {
        var deleted = (_folder ?? throw new InvalidOperationException("Нет открытого изображения.")).DeleteCurrent(remover);
        _cache.Invalidate(deleted.FilePath);
        return ShowCurrentAsync();
    }

    /// <summary>Перечитывает папку и текущий файл с диска.</summary>
    public Task RefreshAsync()
    {
        if (_folder is null)
        {
            return Task.CompletedTask;
        }

        var state = IsLoaded ? CaptureState() : null;
        _folder.Refresh();
        _cache.Clear();
        _displayed = null;
        _pendingState = state?.FilePath == Current?.FilePath ? state : null;
        return ShowCurrentAsync();
    }

    /// <summary>Считает гистограмму изображения на экране в фоновом потоке.</summary>
    public async Task<Histogram?> ComputeHistogramAsync()
    {
        if (!IsLoaded)
        {
            return null;
        }

        // Своя аренда не даст кэшу выгрузить пиксели, если за время расчёта пользователь перейдёт дальше.
        using var lease = await _cache.GetAsync(Current!.FilePath);
        return await Task.Run(lease.Image.ComputeHistogram);
    }

    public void Dispose()
    {
        _lease?.Dispose();
        _lease = null;
        _cache.Dispose();
    }

    private Task OpenAsync(string path, ViewerState? state)
    {
        _folder = ImageFolder.Open(path, _settings.Sort, _settings.SortDescending);
        _cache.Clear();
        _displayed = null;
        _movingBackward = false;
        _pendingState = state;
        _folder.Changed += (_, _) => OnChanged();
        OnChanged();
        return ShowCurrentAsync();
    }

    private Task ShowCurrentAsync()
    {
        _cache.Preload(PreloadQueue());
        if (_loading.IsCompleted)
        {
            _loading = LoadUntilCurrentAsync();
        }

        return _loading;
    }

    /// <summary>
    /// Загружает текущий файл. Если за это время пользователь ушёл дальше, загружает уже новый текущий,
    /// поэтому при быстром листании одновременно декодируется не больше одного файла вне очереди.
    /// </summary>
    private async Task LoadUntilCurrentAsync()
    {
        while (Current != _displayed || (Current is null && Image is not null))
        {
            var entry = Current;
            if (entry is null)
            {
                Display(null, null, error: null);
                return;
            }

            ImageLease? lease = null;
            string? error = null;
            try
            {
                lease = await _cache.GetAsync(entry.FilePath);
            }
            catch (Exception exception) when (exception is ImageDecodeException or OperationCanceledException or OutOfMemoryException)
            {
                error = exception.Message;
            }

            if (Current == entry)
            {
                Display(entry, lease, error);
            }
            else
            {
                lease?.Dispose();
            }
        }
    }

    private void Display(ImageEntry? entry, ImageLease? lease, string? error)
    {
        var previous = _lease;
        _lease = lease;
        _displayed = entry;
        Error = error;
        if (lease is not null)
        {
            Viewport.SetImage(new ImageSize(lease.Image.Width, lease.Image.Height), _settings.OpenZoomMode);
            if (_pendingState is { } state)
            {
                Viewport.Restore(state.ZoomMode, state.Scale, state.CenterX, state.CenterY, state.Rotation);
            }
        }
        else
        {
            Viewport.SetImage(default, _settings.OpenZoomMode);
        }

        _pendingState = null;
        ImageChanged?.Invoke(this, EventArgs.Empty);
        OnChanged();
        previous?.Dispose();
    }

    /// <summary>Соседи текущего файла: сначала ближайшие и те, что впереди по ходу движения.</summary>
    private List<string> PreloadQueue()
    {
        List<string> queue = [];
        if (_folder is null || _folder.Current is null)
        {
            return queue;
        }

        var forward = _movingBackward ? -1 : 1;
        for (var distance = 1; distance <= _settings.PreloadRadius; distance++)
        {
            Add(_folder.CurrentIndex + (distance * forward));
            Add(_folder.CurrentIndex - (distance * forward));
        }

        return queue;

        void Add(int index)
        {
            if (_settings.WrapAround)
            {
                index = ((index % Count) + Count) % Count;
            }

            if (index >= 0 && index < Count && index != CurrentIndex && !queue.Contains(_folder.Items[index].FilePath))
            {
                queue.Add(_folder.Items[index].FilePath);
            }
        }
    }

    private void OnChanged() => Changed?.Invoke(this, EventArgs.Empty);
}
