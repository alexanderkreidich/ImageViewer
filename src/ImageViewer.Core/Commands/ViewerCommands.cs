using ImageViewer.Core.Navigation;
using ImageViewer.Core.Viewing;

namespace ImageViewer.Core.Commands;

/// <summary>Все команды просмотрщика. «Ctrl» на macOS означает и Ctrl, и ⌘.</summary>
public static class ViewerCommands
{
    private const double ZoomStep = 1.25;
    private const double PanStep = 0.1;

    public static IReadOnlyList<ViewerCommand> All { get; } =
    [
        new NavigateCommand(NavigationTarget.Previous, "Предыдущее изображение", "Left", "PageUp"),
        new NavigateCommand(NavigationTarget.Next, "Следующее изображение", "Right", "PageDown", "Space"),
        new NavigateCommand(NavigationTarget.First, "Первое изображение в папке", "Home"),
        new NavigateCommand(NavigationTarget.Last, "Последнее изображение в папке", "End"),

        new ZoomModeCommand(ZoomMode.ActualSize, "Настоящий размер", "A"),
        new ZoomModeCommand(ZoomMode.Fit, "Вписать оптимально", "B", "0", "NumPad0"),
        new ZoomModeCommand(ZoomMode.FitWidth, "Вписать по ширине окна", "Shift+W"),
        new ZoomModeCommand(ZoomMode.FitHeight, "Вписать по высоте окна", "Shift+H"),
        new ZoomStepCommand(ZoomStep, "Увеличить", "+", "Shift++", "Add"),
        new ZoomStepCommand(1 / ZoomStep, "Уменьшить", "-", "Subtract"),

        .. Enumerable.Range(1, 9).Select(n => new ScaleCommand(n, $"{n}00%", $"{n}", $"NumPad{n}")),

        new RotateCommand(true, "Повернуть по часовой стрелке", "R"),
        new RotateCommand(false, "Повернуть против часовой стрелки", "L"),
        new PanCommand(PanStep, 0, "Сдвинуть влево", "Shift+Left"),
        new PanCommand(-PanStep, 0, "Сдвинуть вправо", "Shift+Right"),
        new PanCommand(0, PanStep, "Сдвинуть вверх", "Shift+Up", "Up"),
        new PanCommand(0, -PanStep, "Сдвинуть вниз", "Shift+Down", "Down"),
        new InterfaceCommand(InterfaceAction.ToggleFilePanel, CommandGroup.View, "Атрибуты файла", "I"),
        new InterfaceCommand(InterfaceAction.ToggleInfoLine, CommandGroup.View, "Строка информации", "T"),
        new InterfaceCommand(InterfaceAction.ToggleFullScreen, CommandGroup.View, "Полный экран", "F", "F11"),
        new InterfaceCommand(InterfaceAction.ToggleSlideshow, CommandGroup.View, "Слайд-шоу", "S"),

        new InterfaceCommand(InterfaceAction.OpenFile, CommandGroup.File, "Открыть файл…", "Ctrl+O"),
        new InterfaceCommand(InterfaceAction.Rename, CommandGroup.File, "Переименовать файл…", "F2"),
        new InterfaceCommand(InterfaceAction.Delete, CommandGroup.File, "Удалить в корзину", "Delete", "Ctrl+Back"),
        new InterfaceCommand(InterfaceAction.DeletePermanently, CommandGroup.File, "Удалить безвозвратно", "Shift+Delete"),
        new InterfaceCommand(InterfaceAction.Refresh, CommandGroup.File, "Обновить папку", "F5"),
        new InterfaceCommand(InterfaceAction.SaveState, CommandGroup.File, "Сохранить состояние…", "Ctrl+S"),
        new InterfaceCommand(InterfaceAction.LoadState, CommandGroup.File, "Загрузить состояние…", "Ctrl+L"),

        new InterfaceCommand(InterfaceAction.Settings, CommandGroup.Application, "Настройки…", "F12"),
        new InterfaceCommand(InterfaceAction.Help, CommandGroup.Application, "Справка", "F1"),
        new InterfaceCommand(InterfaceAction.Exit, CommandGroup.Application, "Выход", "Escape"),
    ];

    /// <summary>Клавиши команды для справки и меню. Дубли на цифровом блоке опущены.</summary>
    public static IEnumerable<string> DisplayGestures(ViewerCommand command) => command.Gestures
        .Where(gesture => !gesture.StartsWith("NumPad") && gesture is not ("Add" or "Subtract" or "Shift++"))
        .Select(gesture => gesture
            .Replace("Delete", "Del").Replace("Escape", "Esc").Replace("Back", "Backspace")
            .Replace("Left", "←").Replace("Right", "→").Replace("Up", "↑").Replace("Down", "↓")
            .Replace("Page↑", "PageUp").Replace("Page↓", "PageDown"));

    public static string TitleOf(CommandGroup group) => group switch
    {
        CommandGroup.Navigation => "Навигация по папке",
        CommandGroup.Zoom => "Масштаб",
        CommandGroup.Scale => "Точный масштаб",
        CommandGroup.View => "Вид",
        CommandGroup.File => "Файл",
        _ => "Приложение",
    };
}
