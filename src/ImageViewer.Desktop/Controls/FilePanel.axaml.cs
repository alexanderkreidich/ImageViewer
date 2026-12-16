using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using ImageViewer.Core.Imaging;
using ImageViewer.Core.Metadata;
using ImageViewer.Core.Viewing;

namespace ImageViewer.Desktop.Controls;

/// <summary>Панель «Атрибуты файла». Её можно перетащить за заголовок.</summary>
public sealed partial class FilePanel : UserControl
{
    private readonly IImageInfoReader _reader = new ImageFileInfoReader();
    private readonly TranslateTransform _position = new();
    private readonly DispatcherTimer _cacheTimer = new() { Interval = TimeSpan.FromMilliseconds(500) };
    private ViewerEngine? _engine;
    private Point? _dragStart;

    public FilePanel()
    {
        InitializeComponent();
        RenderTransform = _position;
        _cacheTimer.Tick += (_, _) => UpdateCacheText();

        Header.PointerPressed += (_, e) => _dragStart = e.GetPosition(Parent as Visual) - new Point(_position.X, _position.Y);
        Header.PointerMoved += (_, e) =>
        {
            if (_dragStart is { } start)
            {
                MoveTo(e.GetPosition(Parent as Visual) - start);
            }
        };
        Header.PointerReleased += (_, _) => _dragStart = null;
    }

    public void Attach(ViewerEngine engine)
    {
        _engine = engine;
        engine.ImageChanged += (_, _) => _ = RefreshAsync();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsVisibleProperty)
        {
            _cacheTimer.IsEnabled = IsVisible;
            _ = RefreshAsync();
        }
    }

    /// <summary>Читает сведения о текущем файле. Скрытая панель диск не трогает.</summary>
    public async Task RefreshAsync()
    {
        if (!IsVisible || _engine?.Current is not { } entry)
        {
            DataContext = null;
            return;
        }

        UpdateCacheText();
        var position = $"  [ {_engine.CurrentIndex + 1} / {_engine.Count} ]";
        ImageFileInfo info;
        try
        {
            info = await Task.Run(() => _reader.Read(entry.FilePath));
        }
        catch (ImageDecodeException)
        {
            DataContext = null;
            return;
        }

        if (_engine.Current != entry)
        {
            return;
        }

        DataContext = new FilePanelModel(info, Histogram: null, position);
        var histogram = await _engine.ComputeHistogramAsync();
        if (_engine.Current == entry)
        {
            DataContext = new FilePanelModel(info, histogram, position);
        }
    }

    private void UpdateCacheText()
    {
        const int megabyte = 1024 * 1024;
        if (_engine?.CacheStatistics is { } cache)
        {
            CacheText.Text = $"В памяти изображений: {cache.Count}, занято {cache.UsedBytes / megabyte} из {cache.LimitBytes / megabyte} МБ";
        }
    }

    /// <summary>Сдвигает панель, не давая ей уйти за край окна.</summary>
    private void MoveTo(Point offset)
    {
        var parent = ((Visual)Parent!).Bounds.Size;
        _position.X = Math.Clamp(offset.X, -Bounds.X, Math.Max(-Bounds.X, parent.Width - Bounds.Right));
        _position.Y = Math.Clamp(offset.Y, -Bounds.Y, Math.Max(-Bounds.Y, parent.Height - Bounds.Bottom));
    }
}
