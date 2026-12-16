using Avalonia.Controls;
using ImageViewer.Core.Navigation;
using ImageViewer.Core.Storage;
using ImageViewer.Core.Viewing;

namespace ImageViewer.Desktop.Dialogs;

/// <summary>Диалог настроек. Новые значения лежат в <see cref="Result"/>.</summary>
public sealed partial class SettingsDialog : OverlayDialog
{
    private readonly ViewerSettings _original;

    public SettingsDialog(ViewerSettings settings)
    {
        InitializeComponent();
        _original = settings;
        Fill(ThemeBox, settings.Theme,
            (AppTheme.Dark, "Тёмная"), (AppTheme.Light, "Светлая"), (AppTheme.System, "Как в системе"));
        FillColors(BackgroundBox, settings.Background,
            ("#000000", "Чёрный"), ("#202022", "Тёмно-серый"), ("#808080", "Серый"), ("#FFFFFF", "Белый"));
        FillColors(InfoColorBox, settings.InfoColor,
            ("#00FF00", "Зелёный"), ("#FFFFFF", "Белый"), ("#FFD60A", "Жёлтый"), ("#64D2FF", "Голубой"));
        Fill(ZoomModeBox, settings.OpenZoomMode,
            (ZoomMode.Auto, "100%, большое — вписать"), (ZoomMode.Fit, "Всегда вписывать"),
            (ZoomMode.FitWidth, "По ширине окна"), (ZoomMode.FitHeight, "По высоте окна"),
            (ZoomMode.ActualSize, "Всегда 100%"));
        Fill(SortBox, settings.Sort,
            (SortOrder.Name, "По имени"), (SortOrder.Date, "По дате изменения"),
            (SortOrder.Size, "По размеру"), (SortOrder.Type, "По типу"));
        InfoLineBox.IsChecked = settings.ShowInfoLine;
        FilePanelBox.IsChecked = settings.ShowFilePanel;
        FullScreenBox.IsChecked = settings.FullScreen;
        SmoothBox.IsChecked = settings.SmoothZoom;
        DescendingBox.IsChecked = settings.SortDescending;
        WrapBox.IsChecked = settings.WrapAround;
        ConfirmBox.IsChecked = settings.ConfirmDelete;
        RestoreBox.IsChecked = settings.RestoreLastState;
        SlideshowBox.Value = (decimal)settings.SlideshowSeconds;
        PreloadBox.Value = settings.PreloadRadius;
        MemoryBox.Value = settings.MemoryLimitMb;

        AcceptButton.Click += (_, _) => Close(accepted: true);
        CancelButton.Click += (_, _) => Close(accepted: false);
    }

    public ViewerSettings Result => (_original with
    {
        Theme = Selected<AppTheme>(ThemeBox),
        Background = Selected<string>(BackgroundBox),
        InfoColor = Selected<string>(InfoColorBox),
        ShowInfoLine = InfoLineBox.IsChecked == true,
        ShowFilePanel = FilePanelBox.IsChecked == true,
        FullScreen = FullScreenBox.IsChecked == true,
        OpenZoomMode = Selected<ZoomMode>(ZoomModeBox),
        SmoothZoom = SmoothBox.IsChecked == true,
        Sort = Selected<SortOrder>(SortBox),
        SortDescending = DescendingBox.IsChecked == true,
        WrapAround = WrapBox.IsChecked == true,
        ConfirmDelete = ConfirmBox.IsChecked == true,
        RestoreLastState = RestoreBox.IsChecked == true,
        SlideshowSeconds = (double)(SlideshowBox.Value ?? (decimal)_original.SlideshowSeconds),
        PreloadRadius = (int)(PreloadBox.Value ?? _original.PreloadRadius),
        MemoryLimitMb = (int)(MemoryBox.Value ?? _original.MemoryLimitMb),
    }).Normalize();

    protected override void FocusMainControl() => AcceptButton.Focus();

    /// <summary>Цвет, заданный вручную в файле настроек, остаётся в списке под своим кодом.</summary>
    private static void FillColors(ComboBox box, string selected, params (string Value, string Title)[] items) =>
        Fill(box, selected, items.Any(item => item.Value == selected) ? items : [.. items, (selected, selected)]);

    private static void Fill<T>(ComboBox box, T selected, params (T Value, string Title)[] items)
        where T : notnull
    {
        foreach (var (value, title) in items)
        {
            box.Items.Add(new ComboBoxItem { Content = title, Tag = value });
        }

        box.SelectedIndex = Array.FindIndex(items, item => item.Value.Equals(selected));
    }

    private static T Selected<T>(ComboBox box) => (T)((ComboBoxItem)box.SelectedItem!).Tag!;
}
