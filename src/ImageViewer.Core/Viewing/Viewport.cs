using ImageViewer.Core.Imaging;

namespace ImageViewer.Core.Viewing;

/// <summary>Правило, по которому выбирается масштаб.</summary>
public enum ZoomMode
{
    /// <summary>100 %, а если изображение не помещается — вписать.</summary>
    Auto,

    /// <summary>Вписать в окно целиком, маленькое изображение увеличить.</summary>
    Fit,

    FitWidth,

    FitHeight,

    /// <summary>100 % независимо от размера окна.</summary>
    ActualSize,

    /// <summary>Масштаб задан вручную.</summary>
    Custom,
}

/// <summary>
/// Положение изображения на экране: масштаб, сдвиг и поворот. Все координаты в физических пикселях
/// экрана, поэтому 100 % — это ровно один пиксель изображения на один пиксель экрана.
/// </summary>
public sealed class Viewport
{
    public const double MinScale = 0.01;
    public const double MaxScale = 32;

    private ImageSize _source;

    public event EventHandler? Changed;

    public double ViewWidth { get; private set; }

    public double ViewHeight { get; private set; }

    public ZoomMode Mode { get; private set; } = ZoomMode.Auto;

    public double Scale { get; private set; } = 1;

    /// <summary>Левый верхний угол повёрнутого изображения относительно окна.</summary>
    public double OffsetX { get; private set; }

    public double OffsetY { get; private set; }

    /// <summary>Поворот по часовой стрелке: 0, 90, 180 или 270 градусов.</summary>
    public int Rotation { get; private set; }

    /// <summary>Размер изображения после поворота.</summary>
    public ImageSize Image => Rotation % 180 == 0 ? _source : new ImageSize(_source.Height, _source.Width);

    /// <summary>Точка изображения в центре окна в долях его размера, от 0 до 1.</summary>
    public (double X, double Y) Center { get; private set; } = (0.5, 0.5);

    /// <summary>Изображение больше окна, и его можно перетаскивать.</summary>
    public bool CanPan => !IsEmpty && (Image.Width * Scale > ViewWidth || Image.Height * Scale > ViewHeight);

    private bool IsEmpty => _source.Width == 0 || _source.Height == 0 || ViewWidth <= 0 || ViewHeight <= 0;

    /// <summary>Показывает новое изображение без поворота, масштаб выбирает по правилу.</summary>
    public void SetImage(ImageSize size, ZoomMode mode)
    {
        _source = size;
        Rotation = 0;
        SetMode(mode);
    }

    public void Resize(double width, double height)
    {
        if (width == ViewWidth && height == ViewHeight)
        {
            return;
        }

        ViewWidth = width;
        ViewHeight = height;
        if (Mode == ZoomMode.Custom)
        {
            CenterOn(Center.X, Center.Y);
        }
        else
        {
            ApplyMode();
        }

        OnChanged();
    }

    public void SetMode(ZoomMode mode)
    {
        Mode = mode;
        ApplyMode();
        OnChanged();
    }

    /// <summary>Задаёт масштаб, точка в центре окна остаётся на месте.</summary>
    public void SetScale(double scale) => ZoomAt(scale / Scale, ViewWidth / 2, ViewHeight / 2);

    /// <summary>Увеличивает или уменьшает, точка (x, y) окна остаётся на месте.</summary>
    public void ZoomAt(double factor, double x, double y)
    {
        var scale = Math.Clamp(Scale * factor, MinScale, MaxScale);
        var ratio = scale / Scale;
        Mode = ZoomMode.Custom;
        Scale = scale;
        Place(x - ((x - OffsetX) * ratio), y - ((y - OffsetY) * ratio));
        OnChanged();
    }

    public void Pan(double deltaX, double deltaY)
    {
        Place(OffsetX + deltaX, OffsetY + deltaY);
        OnChanged();
    }

    /// <summary>Поворачивает на четверть оборота по часовой стрелке или против неё.</summary>
    public void Rotate(bool clockwise)
    {
        Rotation = (Rotation + (clockwise ? 90 : 270)) % 360;
        if (Mode == ZoomMode.Custom)
        {
            CenterOn(0.5, 0.5);
        }
        else
        {
            ApplyMode();
        }

        OnChanged();
    }

    /// <summary>Восстанавливает сохранённое положение.</summary>
    public void Restore(ZoomMode mode, double scale, double centerX, double centerY, int rotation)
    {
        Rotation = ((((rotation / 90) % 4) + 4) % 4) * 90;
        Mode = mode;
        if (mode == ZoomMode.Custom)
        {
            Scale = Math.Clamp(scale, MinScale, MaxScale);
        }
        else
        {
            ApplyMode();
        }

        CenterOn(centerX, centerY);
        OnChanged();
    }

    private void ApplyMode()
    {
        if (IsEmpty)
        {
            return;
        }

        var byWidth = ViewWidth / Image.Width;
        var byHeight = ViewHeight / Image.Height;
        Scale = Mode switch
        {
            ZoomMode.Auto => Math.Min(1, Math.Min(byWidth, byHeight)),
            ZoomMode.Fit => Math.Min(MaxScale, Math.Min(byWidth, byHeight)),
            ZoomMode.FitWidth => Math.Min(MaxScale, byWidth),
            ZoomMode.FitHeight => Math.Min(MaxScale, byHeight),
            ZoomMode.ActualSize => 1,
            _ => Scale,
        };
        CenterOn(0.5, 0.5);
    }

    private void CenterOn(double x, double y)
    {
        Center = (x, y);
        Place((ViewWidth / 2) - (x * Image.Width * Scale), (ViewHeight / 2) - (y * Image.Height * Scale));
    }

    /// <summary>
    /// Ставит изображение так, чтобы между ним и краем окна не было щели, а маленькое оказалось по центру.
    /// Целые координаты нужны, чтобы при 100 % пиксели не размывались.
    /// </summary>
    private void Place(double x, double y)
    {
        if (IsEmpty)
        {
            return;
        }

        OffsetX = PlaceAxis(x, Image.Width * Scale, ViewWidth);
        OffsetY = PlaceAxis(y, Image.Height * Scale, ViewHeight);
        Center = (((ViewWidth / 2) - OffsetX) / (Image.Width * Scale), ((ViewHeight / 2) - OffsetY) / (Image.Height * Scale));
    }

    private static double PlaceAxis(double offset, double length, double view) =>
        Math.Round(length <= view ? (view - length) / 2 : Math.Clamp(offset, view - length, 0));

    private void OnChanged() => Changed?.Invoke(this, EventArgs.Empty);
}
