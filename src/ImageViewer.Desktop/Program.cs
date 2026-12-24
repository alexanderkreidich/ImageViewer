using System.Reflection;
using System.Runtime.InteropServices;
using Avalonia;
using ImageViewer.Core.CommandLine;
using ImageViewer.Core.Storage;

namespace ImageViewer.Desktop;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        if (OperatingSystem.IsWindows())
        {
            // У оконной программы в Windows нет своей консоли, подключаемся к той, из которой её запустили.
            AttachConsole(-1);
        }

        ViewerOptions options;
        try
        {
            options = ViewerOptions.Parse(args);
        }
        catch (CommandLineException exception)
        {
            Console.Error.WriteLine(exception.Message);
            Console.Error.WriteLine("Справка: imgview-gui --help");
            return 2;
        }

        if (options.ShowHelp)
        {
            Console.WriteLine(ViewerOptions.HelpText());
            return 0;
        }

        if (options.ShowVersion)
        {
            Console.WriteLine(Assembly.GetExecutingAssembly().GetName().Version?.ToString(3));
            return 0;
        }

        return AppBuilder.Configure(() => new App(options, ViewerStorage.Default))
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace()
            .StartWithClassicDesktopLifetime([]);
    }

    [DllImport("kernel32.dll")]
    private static extern bool AttachConsole(int processId);
}
