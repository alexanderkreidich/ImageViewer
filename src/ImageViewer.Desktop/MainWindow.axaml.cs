using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Styling;
using Avalonia.Threading;
using ImageViewer.Core.CommandLine;
using ImageViewer.Core.Commands;
using ImageViewer.Core.Imaging;
using ImageViewer.Core.Navigation;
using ImageViewer.Core.Storage;
using ImageViewer.Core.Viewing;
using ImageViewer.Desktop.Dialogs;
using ImageViewer.Desktop.Platform;

namespace ImageViewer.Desktop;

/// <summary>Главное окно: принимает команды пользователя и показывает состояние движка.</summary>
public sealed partial class MainWindow : Window
{
    private static readonly TimeSpan ToastDuration = TimeSpan.FromSeconds(2.5);

    private readonly ViewerOptions _options;
    private readonly ViewerStorage _storage;
    private readonly IFileRemover _trash;
    private readonly ViewerEngine _engine;
    private readonly DispatcherTimer _toastTimer = new() { Interval = ToastDuration };
    private readonly DispatcherTimer _slideshowTimer = new();

    public MainWindow(ViewerOptions options, ViewerStorage storage, IFileRemover trash)
    {
        InitializeComponent();
        _options = options;
        _storage = storage;
        _trash = trash;
        var settings = options.ApplyTo(storage.LoadSettings());
        _engine = new ViewerEngine(new MagickImageDecoder(new BitmapPixelBufferFactory()), settings);
        _engine.Changed += (_, _) => UpdateTexts();
        Canvas.Engine = _engine;
        Canvas.ContextMenu = BuildMenu();
        FilePanel.Attach(_engine);

        ApplyAppearance(settings);
        InfoLine.IsVisible = settings.ShowInfoLine;
        FilePanel.IsVisible = settings.ShowFilePanel;
        SetFullScreen(settings.FullScreen);
        UpdateTexts();

        // Клавиши перехватываем до элементов окна, иначе стрелки переключали бы вкладки панели.
        AddHandler(KeyDownEvent, OnHotkey, RoutingStrategies.Tunnel);
        _toastTimer.Tick += (_, _) => HideToast();
        _slideshowTimer.Tick += (_, _) => _ = RunSafelyAsync(ShowNextSlideAsync);

        // Не ждём события Opened: в macOS оно приходит только после анимации полного экрана.
        _ = RunSafelyAsync(OpenInitialAsync);
    }

    internal ViewerEngine Engine => _engine;

    internal OverlayDialog? CurrentDialog => Overlay.Children.OfType<OverlayDialog>().FirstOrDefault();

    /// <summary>Выполняет команду. Ошибки файловой системы показывает пользователю.</summary>
    internal Task ExecuteAsync(ViewerCommand command) => RunSafelyAsync(async () =>
    {
        switch (command)
        {
            case NavigateCommand navigate:
                if (!await _engine.NavigateAsync(navigate.Target) && _engine.Count > 0)
                {
                    ShowToast(_engine.CurrentIndex == 0 && navigate.Target is NavigationTarget.Previous or NavigationTarget.First
                        ? "Это первое изображение в папке"
                        : "Это последнее изображение в папке");
                }

                break;
            case InterfaceCommand { Action: var action }:
                await ExecuteAsync(action);
                break;
            default:
                await _engine.ExecuteAsync(command);
                break;
        }
    });

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        if (CaptureState() is { } state)
        {
            try
            {
                _storage.SaveLastState(state);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // Из-за недоступного диска окно не должно отказываться закрываться.
            }
        }

        base.OnClosing(e);
    }

    protected override void OnClosed(EventArgs e)
    {
        _slideshowTimer.Stop();
        _toastTimer.Stop();
        Canvas.Engine = null;
        _engine.Dispose();
        base.OnClosed(e);
    }

    private async Task OpenInitialAsync()
    {
        if (_options.StatePath is { } statePath)
        {
            await RestoreStateAsync(ApplyOptions(JsonFile.Load<ViewerState>(statePath)), _options.Path);
        }
        else if (_options.Path is { } path)
        {
            await _engine.OpenAsync(path);
        }
        else if (_engine.Settings.RestoreLastState && _storage.LoadLastState() is { } last && File.Exists(last.FilePath))
        {
            await RestoreStateAsync(ApplyOptions(last));
        }

        if (_options.Scale is { } scale && _engine.IsLoaded)
        {
            _engine.Viewport.SetScale(scale);
        }

        if (_options.Slideshow)
        {
            ToggleSlideshow();
        }
    }

    private Task ExecuteAsync(InterfaceAction action)
    {
        switch (action)
        {
            case InterfaceAction.OpenFile:
                return OpenFileAsync();
            case InterfaceAction.Rename:
                return RenameAsync();
            case InterfaceAction.Delete:
                return DeleteAsync(permanently: false);
            case InterfaceAction.DeletePermanently:
                return DeleteAsync(permanently: true);
            case InterfaceAction.Refresh:
                return _engine.RefreshAsync();
            case InterfaceAction.SaveState:
                return SaveStateAsync();
            case InterfaceAction.LoadState:
                return LoadStateAsync();
            case InterfaceAction.ToggleFilePanel:
                FilePanel.IsVisible = !FilePanel.IsVisible;
                break;
            case InterfaceAction.ToggleInfoLine:
                InfoLine.IsVisible = !InfoLine.IsVisible;
                break;
            case InterfaceAction.ToggleFullScreen:
                SetFullScreen(WindowState != WindowState.FullScreen);
                break;
            case InterfaceAction.ToggleSlideshow:
                ToggleSlideshow();
                break;
            case InterfaceAction.Settings:
                return EditSettingsAsync();
            case InterfaceAction.Help:
                return ShowDialogAsync(new HelpDialog());
            case InterfaceAction.Exit when _slideshowTimer.IsEnabled:
                ToggleSlideshow();
                break;
            case InterfaceAction.Exit:
                Close();
                break;
        }

        return Task.CompletedTask;
    }

    private async Task OpenFileAsync()
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Открыть изображение",
            FileTypeFilter =
            [
                new FilePickerFileType("Изображения") { Patterns = [.. ImageFormats.Extensions.Select(extension => "*" + extension)] },
            ],
        });
        if (files.FirstOrDefault()?.TryGetLocalPath() is { } path)
        {
            await _engine.OpenAsync(path);
        }
    }

    private async Task RenameAsync()
    {
        if (_engine.Current is { } current
            && await ShowDialogAsync(new RenameDialog(current.FileName, _engine.RenameCurrent)))
        {
            await FilePanel.RefreshAsync();
        }
    }

    private async Task DeleteAsync(bool permanently)
    {
        if (_engine.Current is not { } current)
        {
            return;
        }

        // Безвозвратное удаление нельзя отменить, поэтому о нём спрашиваем всегда.
        var needsConfirmation = permanently || _engine.Settings.ConfirmDelete;
        if (needsConfirmation && !await ShowDialogAsync(permanently
            ? new ConfirmDialog("Удалить файл безвозвратно?", $"Файл «{current.FileName}» нельзя будет восстановить.", "Удалить")
            : new ConfirmDialog("Переместить файл в корзину?", current.FileName, "В корзину")))
        {
            return;
        }

        await _engine.DeleteCurrentAsync(permanently ? new PermanentFileRemover() : _trash);
        ShowToast(permanently ? $"Файл «{current.FileName}» удалён" : $"Файл «{current.FileName}» перемещён в корзину");
    }

    private async Task SaveStateAsync()
    {
        if (CaptureState() is not { } state)
        {
            return;
        }

        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Сохранить состояние",
            SuggestedFileName = Path.GetFileNameWithoutExtension(state.FilePath) + ViewerState.FileExtension,
            FileTypeChoices = [StateFileType],
        });
        if (file?.TryGetLocalPath() is { } path)
        {
            JsonFile.Save(path, state);
            ShowToast($"Состояние сохранено в «{Path.GetFileName(path)}»");
        }
    }

    private async Task LoadStateAsync()
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Загрузить состояние",
            FileTypeFilter = [StateFileType],
        });
        if (files.FirstOrDefault()?.TryGetLocalPath() is { } path)
        {
            await RestoreStateAsync(JsonFile.Load<ViewerState>(path));
        }
    }

    private static FilePickerFileType StateFileType => new("Состояние ImageViewer") { Patterns = ["*.json"] };

    private ViewerState? CaptureState() => _engine.CaptureState() is { } state
        ? state with
        {
            ShowInfoLine = InfoLine.IsVisible,
            ShowFilePanel = FilePanel.IsVisible,
            FullScreen = WindowState == WindowState.FullScreen,
        }
        : null;

    /// <param name="path">Файл, который нужно показать вместо записанного в состоянии.</param>
    private async Task RestoreStateAsync(ViewerState state, string? path = null)
    {
        InfoLine.IsVisible = state.ShowInfoLine;
        FilePanel.IsVisible = state.ShowFilePanel;
        SetFullScreen(state.FullScreen);
        if (path is null || Path.GetFullPath(path) == state.FilePath)
        {
            await _engine.RestoreAsync(state);
            return;
        }

        // Масштаб, сдвиг и поворот относятся к прежнему снимку, другому файлу они не подходят.
        _engine.Settings = _engine.Settings with { Sort = state.Sort, SortDescending = state.SortDescending };
        await _engine.OpenAsync(path);
    }

    /// <summary>Параметры командной строки важнее того, что записано в сохранённом состоянии.</summary>
    private ViewerState ApplyOptions(ViewerState state)
    {
        var settings = _options.ApplyTo(new ViewerSettings
        {
            FullScreen = state.FullScreen,
            ShowFilePanel = state.ShowFilePanel,
            Sort = state.Sort,
            SortDescending = state.SortDescending,
        });
        return state with
        {
            FullScreen = settings.FullScreen,
            ShowFilePanel = settings.ShowFilePanel,
            Sort = settings.Sort,
            SortDescending = settings.SortDescending,
        };
    }

    private async Task EditSettingsAsync()
    {
        var dialog = new SettingsDialog(_engine.Settings);
        if (await ShowDialogAsync(dialog))
        {
            _engine.Settings = dialog.Result;
            ApplyAppearance(dialog.Result);
            InfoLine.IsVisible = dialog.Result.ShowInfoLine;
            _storage.SaveSettings(dialog.Result);
        }
    }

    private void ApplyAppearance(ViewerSettings settings)
    {
        Application.Current!.RequestedThemeVariant = settings.Theme switch
        {
            AppTheme.Light => ThemeVariant.Light,
            AppTheme.Dark => ThemeVariant.Dark,
            _ => ThemeVariant.Default,
        };
        var background = Color.Parse(settings.Background);
        Canvas.Background = new SolidColorBrush(background);
        Canvas.InvalidateVisual();
        InfoText.Foreground = new SolidColorBrush(Color.Parse(settings.InfoColor));
        var isLight = ((background.R * 299) + (background.G * 587) + (background.B * 114)) / 1000 > 140;
        MessageText.Foreground = isLight ? Brushes.Black : Brushes.White;
    }

    private void SetFullScreen(bool fullScreen) =>
        WindowState = fullScreen ? WindowState.FullScreen : WindowState.Normal;

    private void ToggleSlideshow()
    {
        if (_slideshowTimer.IsEnabled)
        {
            _slideshowTimer.Stop();
            ShowToast("Слайд-шоу остановлено");
            return;
        }

        _slideshowTimer.Interval = TimeSpan.FromSeconds(_engine.Settings.SlideshowSeconds);
        _slideshowTimer.Start();
        ShowToast("Слайд-шоу запущено, Esc — остановить");
    }

    private async Task ShowNextSlideAsync()
    {
        if (CurrentDialog is null && !await _engine.NavigateAsync(NavigationTarget.Next))
        {
            ToggleSlideshow();
        }
    }

    private void UpdateTexts()
    {
        InfoText.Text = _engine.InfoText;
        InfoLine.Opacity = _engine.Current is null ? 0 : 1; // без файла тот же текст стоит по центру
        Title = _engine.Current is { } current ? $"{current.FileName} — ImageViewer" : "ImageViewer";
        MessageText.Text = _engine.Error ?? (_engine.Current is null
            ? $"{_engine.InfoText}\nCtrl+O — открыть файл, F1 — справка"
            : "");
    }

    private void OnHotkey(object? sender, KeyEventArgs e)
    {
        if (CurrentDialog is null && Hotkeys.Find(e) is { } command)
        {
            e.Handled = true;
            _ = ExecuteAsync(command);
        }
    }

    private ContextMenu BuildMenu()
    {
        var menu = new ContextMenu();
        foreach (var group in ViewerCommands.All.GroupBy(command => command.Group))
        {
            if (group.Key is CommandGroup.Application)
            {
                menu.Items.Add(new Separator());
            }

            var items = group.Select(CreateItem).ToList();
            if (group.Key is CommandGroup.Navigation or CommandGroup.Application)
            {
                items.ForEach(item => menu.Items.Add(item));
            }
            else
            {
                menu.Items.Add(new MenuItem { Header = ViewerCommands.TitleOf(group.Key), ItemsSource = items });
            }

            if (group.Key is CommandGroup.Navigation)
            {
                menu.Items.Add(new Separator());
            }
        }

        return menu;

        MenuItem CreateItem(ViewerCommand command)
        {
            var item = new MenuItem { Header = command.Title, InputGesture = Hotkeys.Parse(command.Gestures[0]) };
            item.Click += (_, _) => _ = ExecuteAsync(command);
            return item;
        }
    }

    private async Task<bool> ShowDialogAsync(OverlayDialog dialog)
    {
        dialog.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center;
        dialog.VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center;
        Overlay.Children.Add(dialog);
        Overlay.IsVisible = true;
        try
        {
            return await dialog.Completion;
        }
        finally
        {
            Overlay.Children.Remove(dialog);
            Overlay.IsVisible = false;
            Canvas.Focus();
        }
    }

    private void ShowToast(string text)
    {
        ToastText.Text = text;
        Toast.IsVisible = true;
        _toastTimer.Stop();
        _toastTimer.Start();
    }

    private void HideToast()
    {
        _toastTimer.Stop();
        Toast.IsVisible = false;
    }

    private async Task RunSafelyAsync(Func<Task> action)
    {
        try
        {
            await action();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException
            or InvalidDataException or NotSupportedException)
        {
            ShowToast(exception.Message);
        }
    }
}
