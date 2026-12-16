using Avalonia;
using Avalonia.Headless;
using ImageViewer.Core.CommandLine;
using ImageViewer.Core.Storage;
using ImageViewer.Desktop;
using ImageViewer.Tests.Desktop;

[assembly: AvaloniaTestApplication(typeof(TestApp))]

namespace ImageViewer.Tests.Desktop;

public static class TestApp
{
    public static AppBuilder BuildAvaloniaApp() => AppBuilder
        .Configure(() => new App(ViewerOptions.Parse([]), new ViewerStorage(Path.GetTempPath())))
        .UseSkia()
        .WithInterFont()
        .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}
