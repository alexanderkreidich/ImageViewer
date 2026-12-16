using Avalonia.Controls;
using Avalonia.Interactivity;

namespace ImageViewer.Desktop.Dialogs;

/// <summary>
/// Диалог поверх изображения. Отдельное окно в полноэкранном режиме macOS открылось бы
/// на другом рабочем столе, поэтому диалоги живут внутри главного окна.
/// </summary>
public abstract class OverlayDialog : UserControl
{
    private readonly TaskCompletionSource<bool> _completion = new();

    /// <summary>true — пользователь подтвердил действие, false — отменил.</summary>
    public Task<bool> Completion => _completion.Task;

    /// <summary>Ставит фокус на главный элемент.</summary>
    protected abstract void FocusMainControl();

    /// <summary>До первой раскладки элементы ещё не принимают фокус, поэтому ставим его здесь.</summary>
    protected override void OnLoaded(RoutedEventArgs e)
    {
        base.OnLoaded(e);
        FocusMainControl();
    }

    protected void Close(bool accepted) => _completion.TrySetResult(accepted);
}
