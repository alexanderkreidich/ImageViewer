using ImageViewer.Core.Navigation;
using ImageViewer.Core.Viewing;

namespace ImageViewer.Core.Commands;

/// <summary>Раздел справки и контекстного меню.</summary>
public enum CommandGroup
{
    Navigation,
    Zoom,
    Scale,
    View,
    File,
    Application,
}

/// <summary>
/// Действие просмотрщика. Название и клавиши хранятся здесь, чтобы меню, обработчик клавиатуры
/// и справка F1 не расходились.
/// </summary>
/// <param name="Gestures">Сочетания клавиш. Первое показывается в меню.</param>
public abstract record ViewerCommand(CommandGroup Group, string Title, params string[] Gestures);

/// <summary>Переход к другому файлу папки.</summary>
public sealed record NavigateCommand(NavigationTarget Target, string Title, params string[] Gestures)
    : ViewerCommand(CommandGroup.Navigation, Title, Gestures);

/// <summary>Масштаб по правилу.</summary>
public sealed record ZoomModeCommand(ZoomMode Mode, string Title, params string[] Gestures)
    : ViewerCommand(CommandGroup.Zoom, Title, Gestures);

/// <summary>Точный масштаб.</summary>
public sealed record ScaleCommand(double Scale, string Title, params string[] Gestures)
    : ViewerCommand(CommandGroup.Scale, Title, Gestures);

/// <summary>Увеличение или уменьшение на шаг.</summary>
public sealed record ZoomStepCommand(double Factor, string Title, params string[] Gestures)
    : ViewerCommand(CommandGroup.Zoom, Title, Gestures);

/// <summary>Сдвиг на долю окна.</summary>
public sealed record PanCommand(double X, double Y, string Title, params string[] Gestures)
    : ViewerCommand(CommandGroup.View, Title, Gestures);

public sealed record RotateCommand(bool Clockwise, string Title, params string[] Gestures)
    : ViewerCommand(CommandGroup.View, Title, Gestures);

/// <summary>Действие, которое выполняет графический интерфейс: диалог, панель, режим окна.</summary>
public sealed record InterfaceCommand(InterfaceAction Action, CommandGroup Group, string Title, params string[] Gestures)
    : ViewerCommand(Group, Title, Gestures);

public enum InterfaceAction
{
    OpenFile,
    Rename,
    Delete,
    DeletePermanently,
    Refresh,
    SaveState,
    LoadState,
    ToggleFilePanel,
    ToggleInfoLine,
    ToggleFullScreen,
    ToggleSlideshow,
    Settings,
    Help,
    Exit,
}
