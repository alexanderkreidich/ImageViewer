using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using ImageViewer.Core.CommandLine;
using ImageViewer.Core.Navigation;
using ImageViewer.Core.Storage;

namespace ImageViewer.Desktop;

public sealed class App(ViewerOptions options, ViewerStorage storage) : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = new MainWindow(options, storage, new TrashFileRemover());
        }

        base.OnFrameworkInitializationCompleted();
    }
}
