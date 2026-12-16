using System.Text.RegularExpressions;
using ImageViewer.Core.Navigation;
using ImageViewer.Core.Viewing;

namespace ImageViewer.Core.Storage;

public enum AppTheme
{
    System,
    Light,
    Dark,
}

/// <summary>Пользовательские настройки.</summary>
public sealed partial record ViewerSettings
{
    public AppTheme Theme { get; init; } = AppTheme.Dark;

    /// <summary>Фон вокруг изображения, #RRGGBB.</summary>
    public string Background { get; init; } = "#000000";

    /// <summary>Цвет строки информации, #RRGGBB.</summary>
    public string InfoColor { get; init; } = "#00FF00";

    public bool ShowInfoLine { get; init; } = true;

    public bool ShowFilePanel { get; init; }

    public bool FullScreen { get; init; } = true;

    /// <summary>Масштаб после перехода к другому изображению.</summary>
    public ZoomMode OpenZoomMode { get; init; } = ZoomMode.Auto;

    /// <summary>Сглаживать пиксели при увеличении.</summary>
    public bool SmoothZoom { get; init; } = true;

    public SortOrder Sort { get; init; } = SortOrder.Name;

    public bool SortDescending { get; init; }

    /// <summary>После последнего файла переходить к первому.</summary>
    public bool WrapAround { get; init; }

    public bool ConfirmDelete { get; init; } = true;

    /// <summary>При запуске без файла открывать то, что было открыто в прошлый раз.</summary>
    public bool RestoreLastState { get; init; } = true;

    public double SlideshowSeconds { get; init; } = 4;

    /// <summary>Сколько соседних файлов загружать заранее с каждой стороны.</summary>
    public int PreloadRadius { get; init; } = 2;

    /// <summary>Лимит памяти для изображений, МБ.</summary>
    public int MemoryLimitMb { get; init; } = 1024;

    public long MemoryLimitBytes => MemoryLimitMb * 1024L * 1024L;

    /// <summary>Приводит значения из файла или командной строки к допустимым.</summary>
    public ViewerSettings Normalize() => this with
    {
        Background = IsColor(Background) ? Background : "#000000",
        InfoColor = IsColor(InfoColor) ? InfoColor : "#00FF00",
        OpenZoomMode = OpenZoomMode == ZoomMode.Custom ? ZoomMode.Auto : OpenZoomMode,
        SlideshowSeconds = Math.Clamp(SlideshowSeconds, 0.5, 3600),
        PreloadRadius = Math.Clamp(PreloadRadius, 0, 20),
        MemoryLimitMb = Math.Clamp(MemoryLimitMb, 64, 65536),
    };

    public static bool IsColor(string value) => ColorPattern().IsMatch(value);

    [GeneratedRegex("^#[0-9A-Fa-f]{6}$")]
    private static partial Regex ColorPattern();
}
