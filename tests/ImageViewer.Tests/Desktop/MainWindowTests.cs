using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ImageMagick;
using ImageViewer.Core.CommandLine;
using ImageViewer.Core.Commands;
using ImageViewer.Core.Navigation;
using ImageViewer.Core.Storage;
using ImageViewer.Core.Viewing;
using ImageViewer.Desktop;
using ImageViewer.Desktop.Controls;
using ImageViewer.Desktop.Dialogs;
using ImageViewer.Desktop.Platform;

namespace ImageViewer.Tests.Desktop;

/// <summary>Управляет главным окном так же, как пользователь: клавишами и мышью.</summary>
public sealed class MainWindowTests : IDisposable
{
    private readonly TestImages _images = new();
    private readonly TestImages _data = new();
    private readonly FakeTrash _trash = new();
    private MainWindow _window = null!;

    private ViewerEngine Engine => _window.Engine;

    public void Dispose()
    {
        _window?.Close();
        _images.Dispose();
        _data.Dispose();
    }

    [AvaloniaFact]
    public async Task ArrowsHomeAndEndMoveThroughFolder()
    {
        await OpenAsync("2.png", "1.png", "2.png", "3.png", "4.png");

        await PressAsync(PhysicalKey.ArrowRight);
        Assert.Equal("3.png", Engine.Current!.FileName);
        await PressAsync(PhysicalKey.ArrowLeft);
        Assert.Equal("2.png", Engine.Current!.FileName);
        await PressAsync(PhysicalKey.End);
        Assert.Equal("4.png", Engine.Current!.FileName);
        await PressAsync(PhysicalKey.Home);
        Assert.Equal("1.png", Engine.Current!.FileName);
    }

    [AvaloniaFact]
    public async Task ZoomKeysFollowAssignment()
    {
        // Окно 1000×800, изображение 2000×1000.
        _images.Add("wide.png", 2000, 1000);
        await OpenAsync("wide.png");
        Assert.Equal(0.5, Engine.Viewport.Scale, 6);

        await PressAsync(PhysicalKey.A);
        Assert.Equal(1, Engine.Viewport.Scale, 6);
        await PressAsync(PhysicalKey.B);
        Assert.Equal(0.5, Engine.Viewport.Scale, 6);
        await PressAsync(PhysicalKey.H, RawInputModifiers.Shift);
        Assert.Equal(0.8, Engine.Viewport.Scale, 6);
        await PressAsync(PhysicalKey.W, RawInputModifiers.Shift);
        Assert.Equal(0.5, Engine.Viewport.Scale, 6);

        for (var digit = 1; digit <= 9; digit++)
        {
            await PressAsync(PhysicalKey.Digit0 + digit);
            Assert.Equal(digit, Engine.Viewport.Scale, 6);
        }

        await PressAsync(PhysicalKey.Digit0);
        Assert.Equal(0.5, Engine.Viewport.Scale, 6);
        await PressAsync(PhysicalKey.Equal, RawInputModifiers.Shift);
        Assert.Equal(0.625, Engine.Viewport.Scale, 6);
        await PressAsync(PhysicalKey.Minus);
        Assert.Equal(0.5, Engine.Viewport.Scale, 6);
    }

    [AvaloniaFact]
    public async Task HotkeysWorkInRussianLayout()
    {
        _images.Add("wide.png", 2000, 1000);
        await OpenAsync("wide.png");

        _window.KeyPress(Key.None, RawInputModifiers.None, PhysicalKey.A, "ф");
        await SettleAsync();

        Assert.Equal(1, Engine.Viewport.Scale, 6);
    }

    [AvaloniaFact]
    public async Task DrawsImageWithRotation()
    {
        await OpenAsync("1.png", "1.png");
        Assert.Equal(Avalonia.Media.Colors.Red, PixelAt(470, 380));
        Assert.Equal(Avalonia.Media.Colors.Lime, PixelAt(530, 380));
        Assert.Equal(Avalonia.Media.Colors.Blue, PixelAt(470, 420));
        Assert.Equal(Avalonia.Media.Colors.Black, PixelAt(300, 400));

        await PressAsync(PhysicalKey.R);

        Assert.Equal(Avalonia.Media.Colors.Blue, PixelAt(480, 370));
        Assert.Equal(Avalonia.Media.Colors.Red, PixelAt(520, 370));
    }

    [AvaloniaFact]
    public async Task DrawsReducedLevelOfLargeImageInPlace()
    {
        _images.Add("large.png", 10000, 8000);
        await OpenAsync("large.png");

        Assert.Equal(0.1, Engine.Viewport.Scale, 6);
        Assert.Equal(Avalonia.Media.Colors.Red, PixelAt(480, 380));
        Assert.Equal(Avalonia.Media.Colors.Lime, PixelAt(520, 380));
        Assert.Equal(Avalonia.Media.Colors.Blue, PixelAt(480, 420));
        Assert.Equal(Avalonia.Media.Colors.White, PixelAt(990, 790));
    }

    [AvaloniaFact]
    public async Task TransparentImageIsDrawnOverCheckerboard()
    {
        using (var image = new MagickImage(MagickColors.Transparent, 200, 200))
        {
            image.Write(_images.PathOf("clear.png"));
        }

        await OpenAsync("clear.png");

        var colors = Enumerable.Range(0, 16).Select(offset => PixelAt(450 + offset, 350)).ToHashSet();
        Assert.Contains(Avalonia.Media.Colors.White, colors);
        Assert.Contains(Avalonia.Media.Colors.LightGray, colors);
    }

    [AvaloniaFact]
    public async Task MouseWheelZoomsAndDragPans()
    {
        _images.Add("large.png", 4000, 4000);
        await OpenAsync("large.png");

        _window.MouseWheel(new Point(500, 400), new Vector(0, 1));
        Assert.Equal(0.2 * 1.2, Engine.Viewport.Scale, 6);

        await PressAsync(PhysicalKey.A);
        var (x, y) = (Engine.Viewport.OffsetX, Engine.Viewport.OffsetY);
        _window.MouseDown(new Point(500, 400), MouseButton.Left);
        _window.MouseMove(new Point(450, 430));
        _window.MouseUp(new Point(450, 430), MouseButton.Left);
        _window.MouseMove(new Point(100, 100));

        Assert.Equal((x - 50, y + 30), (Engine.Viewport.OffsetX, Engine.Viewport.OffsetY));
    }

    [AvaloniaFact]
    public async Task F2RenamesFile()
    {
        await OpenAsync("1.png", "1.png", "2.png");

        await PressAsync(PhysicalKey.F2);
        Assert.IsType<RenameDialog>(_window.CurrentDialog);
        _window.KeyTextInput("2");
        Assert.Equal("2", _window.CurrentDialog!.FindControl<TextBox>("NameBox")!.Text);
        await PressAsync(PhysicalKey.Enter);
        Assert.NotNull(_window.CurrentDialog); // имя занято, диалог остаётся открытым
        Assert.True(File.Exists(_images.PathOf("1.png")));

        _window.KeyTextInput("новое");
        await PressAsync(PhysicalKey.Enter);

        Assert.Null(_window.CurrentDialog);
        Assert.False(File.Exists(_images.PathOf("1.png")));
        Assert.Contains("новое", Engine.Current!.FileName);
        Assert.True(File.Exists(Engine.Current.FilePath));
    }

    [AvaloniaFact]
    public async Task DeleteAsksAndMovesFileToTrash()
    {
        await OpenAsync("1.png", "1.png", "2.png");

        await PressAsync(PhysicalKey.Delete);
        await PressAsync(PhysicalKey.Escape);
        Assert.Empty(_trash.Removed);
        Assert.Equal(2, Engine.Count);

        await PressAsync(PhysicalKey.Delete);
        await PressAsync(PhysicalKey.Enter);
        Assert.Equal([_images.PathOf("1.png")], _trash.Removed);
        Assert.Equal("2.png", Engine.Current!.FileName);
        Assert.Equal(1, Engine.Count);
    }

    [AvaloniaFact]
    public async Task FilePanelShowsAttributesAndHistogram()
    {
        await OpenAsync("1.png", "1.png", "2.png");

        await PressAsync(PhysicalKey.I);
        var panel = _window.FindControl<FilePanel>("FilePanel")!;
        await WaitUntil(() => panel.DataContext is FilePanelModel { Histogram: not null });

        var model = (FilePanelModel)panel.DataContext!;
        Assert.Equal("1.png", model.FileName);
        Assert.StartsWith("PNG", model.Type);
        Assert.Equal("120 x 80 (0.01 MP)  24 bit", model.Dimensions);

        await PressAsync(PhysicalKey.ArrowRight);
        await WaitUntil(() => panel.DataContext is FilePanelModel { FileName: "2.png" });

        await PressAsync(PhysicalKey.I);
        Assert.False(panel.IsVisible);
    }

    [AvaloniaFact]
    public async Task F1ShowsHelpAndEscapeClosesOnlyHelp()
    {
        await OpenAsync("1.png", "1.png");

        await PressAsync(PhysicalKey.F1);
        Assert.IsType<HelpDialog>(_window.CurrentDialog);
        var texts = _window.CurrentDialog.GetVisualDescendants().OfType<TextBlock>().Select(block => block.Text).ToList();
        Assert.All(ViewerCommands.All, command => Assert.Contains(command.Title, texts));
        Assert.All(ViewerOptions.All, option => Assert.Contains(option.Usage, texts));

        await PressAsync(PhysicalKey.Escape);
        Assert.Null(_window.CurrentDialog);
        Assert.True(_window.IsVisible);
    }

    [AvaloniaFact]
    public async Task SettingsAreAppliedAndSaved()
    {
        await OpenAsync("1.png", "1.png");

        await PressAsync(PhysicalKey.F12);
        var dialog = Assert.IsType<SettingsDialog>(_window.CurrentDialog);
        dialog.FindControl<ComboBox>("BackgroundBox")!.SelectedIndex = 3;
        dialog.FindControl<NumericUpDown>("MemoryBox")!.Value = 256;
        await PressAsync(PhysicalKey.Enter);

        Assert.Equal(Avalonia.Media.Colors.White, PixelAt(300, 400));
        var saved = new ViewerStorage(_data.Directory).LoadSettings();
        Assert.Equal(("#FFFFFF", 256), (saved.Background, saved.MemoryLimitMb));
        Assert.Equal(256L * 1024 * 1024, Engine.CacheStatistics.LimitBytes);
    }

    [AvaloniaFact]
    public async Task LaunchWithoutFileOpensCurrentFolder()
    {
        _images.Add("1.png");
        _images.Add("2.png");
        new ViewerStorage(_data.Directory).SaveLastState(new ViewerState { FilePath = _data.Add("last.png") });
        var previous = Directory.GetCurrentDirectory();
        Directory.SetCurrentDirectory(_images.Directory);
        try
        {
            await LaunchAsync();
        }
        finally
        {
            Directory.SetCurrentDirectory(previous);
        }

        Assert.Equal(("1.png", 2), (Engine.Current!.FileName, Engine.Count));
    }

    [AvaloniaFact]
    public async Task ClosedWindowStateCanBeOpenedAgain()
    {
        await OpenAsync("2.png", "1.png", "2.png");
        await PressAsync(PhysicalKey.Digit3);
        await PressAsync(PhysicalKey.L);
        _window.Close();

        await LaunchAsync("--state", new ViewerStorage(_data.Directory).LastStatePath);

        Assert.Equal("2.png", Engine.Current!.FileName);
        Assert.Equal((3, 270), (Engine.Viewport.Scale, Engine.Viewport.Rotation));
    }

    [AvaloniaFact]
    public async Task StateFileFromCommandLineIsOpened()
    {
        var state = new ViewerState { FilePath = _images.Add("1.png"), ZoomMode = ZoomMode.Custom, Scale = 5, ShowFilePanel = true };
        var path = _data.PathOf("work.imgview.json");
        JsonFile.Save(path, state);

        await LaunchAsync("--state", path);

        Assert.Equal(5, Engine.Viewport.Scale);
        Assert.True(_window.FindControl<FilePanel>("FilePanel")!.IsVisible);
    }

    [AvaloniaTheory]
    [InlineData("1.png", 5, 90)] // тот же файл: вместе с масштабом и поворотом
    [InlineData("2.png", 1, 0)]  // другой файл: масштаб и поворот прежнего снимка ему не подходят
    public async Task FileIsOpenedInSavedState(string file, double scale, int rotation)
    {
        _images.Add("2.png");
        var path = _data.PathOf("work.imgview.json");
        JsonFile.Save(path, new ViewerState
        {
            FilePath = _images.Add("1.png"),
            SortDescending = true,
            ZoomMode = ZoomMode.Custom,
            Scale = 5,
            Rotation = 90,
            ShowInfoLine = false,
            ShowFilePanel = true,
        });

        await LaunchAsync(_images.PathOf(file), "--state", path);

        Assert.Equal(file, Engine.Current!.FileName);
        Assert.Equal((scale, rotation), (Engine.Viewport.Scale, Engine.Viewport.Rotation));
        Assert.True(Engine.CaptureState()!.SortDescending);
        Assert.False(_window.FindControl<Control>("InfoLine")!.IsVisible);
        Assert.True(_window.FindControl<FilePanel>("FilePanel")!.IsVisible);
    }

    [AvaloniaFact]
    public async Task CommandLineWinsOverSavedState()
    {
        var path = _data.PathOf("work.imgview.json");
        JsonFile.Save(path, new ViewerState { FilePath = _images.Add("1.png"), FullScreen = true });

        await LaunchAsync("--state", path, "--panel");

        Assert.Equal("1.png", Engine.Current!.FileName);
        Assert.Equal(WindowState.Normal, _window.WindowState);
        Assert.True(_window.FindControl<FilePanel>("FilePanel")!.IsVisible);
    }

    [AvaloniaTheory]
    [InlineData(1000)]
    [InlineData(480)] // самое узкое окно
    public async Task LongNameDoesNotPushInfoOutOfWindow(int width)
    {
        await OpenAsync(new string('я', 100) + ".png", new string('я', 100) + ".png");
        _window.Width = width;
        await SettleAsync();

        var texts = _window.FindControl<Border>("InfoLine")!.GetVisualDescendants().OfType<TextBlock>().ToList();
        Assert.Equal(4, texts.Count);
        Assert.All(texts, text => Assert.InRange(text.TranslatePoint(new Point(text.Bounds.Width, 0), _window)!.Value.X, 1, width));
    }

    [AvaloniaFact]
    public async Task MissingFileIsReportedInsteadOfCrash()
    {
        await LaunchAsync(_images.PathOf("none.png"));

        Assert.Contains("none.png", _window.FindControl<TextBlock>("ToastText")!.Text);
    }

    [AvaloniaFact]
    public void EveryCommandHasUniqueValidHotkey()
    {
        var gestures = ViewerCommands.All.SelectMany(command => command.Gestures).Select(Hotkeys.Parse).ToList();

        Assert.Equal(gestures.Count, gestures.Distinct().Count());
        Assert.All(ViewerCommands.All, command => Assert.NotEmpty(command.Gestures));
    }

    private async Task OpenAsync(string current, params string[] files)
    {
        foreach (var file in files)
        {
            _images.Add(file);
        }

        await LaunchAsync(_images.PathOf(current));
        Assert.Null(Engine.Error);
        Assert.True(Engine.IsLoaded);
    }

    private async Task LaunchAsync(params string[] arguments)
    {
        _window = new MainWindow(
            ViewerOptions.Parse([.. arguments, "--windowed"]), new ViewerStorage(_data.Directory), _trash)
        {
            Width = 1000,
            Height = 800,
        };
        _window.Show();
        await SettleAsync();
    }

    private async Task PressAsync(PhysicalKey key, RawInputModifiers modifiers = RawInputModifiers.None)
    {
        _window.KeyPressQwerty(key, modifiers);
        _window.KeyReleaseQwerty(key, modifiers);
        await SettleAsync();
    }

    /// <summary>Ждёт, пока окно обработает событие и загрузит текущий файл.</summary>
    private async Task SettleAsync()
    {
        await Task.Delay(20);
        await WaitUntil(() => Engine.Current is null || Engine.IsLoaded || Engine.Error is not null);
        Dispatcher.UIThread.RunJobs();
    }

    private static async Task WaitUntil(Func<bool> condition)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        while (!condition())
        {
            await Task.Delay(5, timeout.Token);
        }
    }

    private Avalonia.Media.Color PixelAt(int x, int y)
    {
        using var frame = _window.CaptureRenderedFrame()!;
        using var pixels = frame.Lock();
        var pixel = new byte[4];
        Marshal.Copy(pixels.Address + (y * pixels.RowBytes) + (x * 4), pixel, 0, 4);
        var isRgba = pixels.Format == Avalonia.Platform.PixelFormat.Rgba8888;
        return Avalonia.Media.Color.FromRgb(pixel[isRgba ? 0 : 2], pixel[1], pixel[isRgba ? 2 : 0]);
    }

    private sealed class FakeTrash : IFileRemover
    {
        public List<string> Removed { get; } = [];

        public void Remove(string path)
        {
            File.Delete(path);
            Removed.Add(path);
        }
    }
}
