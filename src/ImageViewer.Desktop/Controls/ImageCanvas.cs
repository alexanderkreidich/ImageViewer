using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using ImageViewer.Core.Viewing;
using ImageViewer.Desktop.Platform;

namespace ImageViewer.Desktop.Controls;

/// <summary>Рисует изображение движка и переводит движения мыши в масштаб и сдвиг.</summary>
public sealed class ImageCanvas : Control
{
    private const double WheelStep = 1.2;

    private static readonly Cursor PanCursor = new(StandardCursorType.SizeAll);

    /// <summary>Шахматный узор под прозрачными изображениями.</summary>
    private static readonly DrawingBrush Checkerboard = new DrawingBrush
    {
        TileMode = TileMode.Tile,
        DestinationRect = new RelativeRect(0, 0, 16, 16, RelativeUnit.Absolute),
        Drawing = new DrawingGroup
        {
            Children =
            {
                new GeometryDrawing { Brush = Brushes.White, Geometry = Geometry.Parse("M0,0 H16 V16 H0 Z") },
                new GeometryDrawing { Brush = Brushes.LightGray, Geometry = Geometry.Parse("M0,0 H8 V8 H0 Z M8,8 H16 V16 H8 Z") },
            },
        },
    };

    private ViewerEngine? _engine;
    private Point? _dragPosition;

    public ImageCanvas()
    {
        Focusable = true;
        ClipToBounds = true;
        PointerTouchPadGestureMagnify += (_, e) =>
        {
            Zoom(1 + e.Delta.X, e.GetPosition(this));
            e.Handled = true;
        };
    }

    public ViewerEngine? Engine
    {
        get => _engine;
        set
        {
            _engine = value;
            if (_engine is not null)
            {
                _engine.Changed += (_, _) => InvalidateVisual();
                UpdateViewSize();
            }
        }
    }

    public IBrush Background { get; set; } = Brushes.Black;

    /// <summary>Сколько физических пикселей экрана в единице измерения Avalonia.</summary>
    private double Scaling => TopLevel.GetTopLevel(this)?.RenderScaling ?? 1;

    public override void Render(DrawingContext context)
    {
        context.FillRectangle(Background, new Rect(Bounds.Size));
        if (_engine?.Image is not { } image)
        {
            return;
        }

        var viewport = _engine.Viewport;
        var pixel = 1 / Scaling;
        var width = viewport.Image.Width * viewport.Scale * pixel;
        var height = viewport.Image.Height * viewport.Scale * pixel;
        var area = new Rect(viewport.OffsetX * pixel, viewport.OffsetY * pixel, width, height);
        if (image.HasAlpha)
        {
            context.FillRectangle(Checkerboard, area);
        }

        var transform = Matrix.CreateTranslation(-image.Width / 2.0, -image.Height / 2.0)
            * Matrix.CreateRotation(Matrix.ToRadians(viewport.Rotation))
            * Matrix.CreateScale(viewport.Scale * pixel, viewport.Scale * pixel)
            * Matrix.CreateTranslation(area.Center);
        var smooth = viewport.Scale < 1 || _engine.Settings.SmoothZoom;
        var options = new RenderOptions
        {
            BitmapInterpolationMode = smooth ? BitmapInterpolationMode.HighQuality : BitmapInterpolationMode.None,
        };
        var bitmap = ((BitmapPixelBuffer)image.Levels[image.SelectLevel(viewport.Scale)]).Bitmap;
        using (context.PushRenderOptions(options))
        using (context.PushTransform(transform))
        {
            context.DrawImage(bitmap, new Rect(0, 0, image.Width, image.Height));
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (TopLevel.GetTopLevel(this) is { } topLevel)
        {
            topLevel.ScalingChanged += (_, _) => UpdateViewSize();
        }
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        UpdateViewSize();
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        Zoom(Math.Pow(WheelStep, e.Delta.Y), e.GetPosition(this));
        e.Handled = true;
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        Focus();
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed || _engine is null)
        {
            return;
        }

        var position = e.GetPosition(this);
        if (e.ClickCount == 2)
        {
            ToggleActualSize(position);
        }
        else if (_engine.Viewport.CanPan)
        {
            _dragPosition = position;
            Cursor = PanCursor;
            e.Pointer.Capture(this);
        }
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (_dragPosition is { } previous)
        {
            var position = e.GetPosition(this);
            var delta = (position - previous) * Scaling;
            _dragPosition = position;
            _engine!.Viewport.Pan(delta.X, delta.Y);
        }
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        e.Pointer.Capture(null);
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        _dragPosition = null;
        Cursor = null;
    }

    private void Zoom(double factor, Point position)
    {
        if (_engine?.Image is not null)
        {
            _engine.Viewport.ZoomAt(factor, position.X * Scaling, position.Y * Scaling);
        }
    }

    /// <summary>Двойной щелчок показывает 100 % в точке под курсором, повторный — возвращает исходный вид.</summary>
    private void ToggleActualSize(Point position)
    {
        var viewport = _engine!.Viewport;
        if (viewport.Scale == 1)
        {
            viewport.SetMode(ZoomMode.Auto);
        }
        else
        {
            Zoom(1 / viewport.Scale, position);
        }
    }

    private void UpdateViewSize() => _engine?.Viewport.Resize(Bounds.Width * Scaling, Bounds.Height * Scaling);
}
