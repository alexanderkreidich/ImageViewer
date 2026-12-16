using ImageViewer.Core.Navigation;
using ImageViewer.Core.Viewing;

namespace ImageViewer.Core.Storage;

/// <summary>Состояние работающего приложения: что открыто и как показано.</summary>
public sealed record ViewerState
{
    /// <summary>Расширение файлов состояния.</summary>
    public const string FileExtension = ".imgview.json";

    public required string FilePath { get; init; }

    public SortOrder Sort { get; init; }

    public bool SortDescending { get; init; }

    public ZoomMode ZoomMode { get; init; }

    public double Scale { get; init; } = 1;

    /// <summary>Точка изображения в центре окна в долях его размера.</summary>
    public double CenterX { get; init; } = 0.5;

    public double CenterY { get; init; } = 0.5;

    public int Rotation { get; init; }

    public bool ShowInfoLine { get; init; } = true;

    public bool ShowFilePanel { get; init; }

    public bool FullScreen { get; init; } = true;
}
