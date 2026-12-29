using System.Diagnostics;
using System.Globalization;
using ImageViewer.Core.CommandLine;
using ImageViewer.Core.Imaging;
using ImageViewer.Core.Metadata;
using ImageViewer.Core.Navigation;
using ImageViewer.Core.Storage;
using ImageViewer.Core.Viewing;

namespace ImageViewer.Cli;

/// <summary>Операции просмотрщика в терминале. Вся работа идёт через библиотеку ImageViewer.Core.</summary>
internal static class Commands
{
    private const int MegaByte = 1024 * 1024;

    private static readonly (string Usage, string Description)[] Help =
    [
        ("open <файл>", "открыть в окне в том виде, в каком его закрыли"),
        ("list [папка] [--sort name|date|size|type] [--desc]", "список изображений с размерами, без папки — в текущей"),
        ("info <файл>", "атрибуты файла, EXIF и комментарий"),
        ("histogram <файл>", "гистограмма яркости"),
        ("rename <файл> <новое имя>", "переименовать файл"),
        ("delete <файл> [--permanent]", "удалить в корзину или безвозвратно"),
        ("bench <папка> [--memory МБ] [--preload N]", "пролистать папку с предзагрузкой и без неё"),
        ("help", "эта справка"),
    ];

    public static async Task<int> RunAsync(string[] args)
    {
        switch (args)
        {
            case [] or ["help" or "--help" or "-h", ..]:
                ShowHelp();
                return 0;
            case ["open", var path]:
                Open(path);
                return 0;
            case ["list", .. var rest]:
                List(ViewerOptions.Parse(rest));
                return 0;
            case ["info", var path]:
                ShowInfo(path);
                return 0;
            case ["histogram", var path]:
                ShowHistogram(path);
                return 0;
            case ["rename", var path, var newName]:
                var renamed = OpenFile(path).RenameCurrent(newName);
                Console.WriteLine($"{Path.GetFileName(path)} → {renamed.FileName}");
                return 0;
            case ["delete", var path]:
                Delete(path, new TrashFileRemover(), "перемещён в корзину");
                return 0;
            case ["delete", var path, "--permanent"]:
                Delete(path, new PermanentFileRemover(), "удалён безвозвратно");
                return 0;
            case ["bench", .. var rest]:
                await BenchAsync(ViewerOptions.Parse(rest));
                return 0;
            default:
                throw new CommandLineException($"Неизвестная команда или неверные параметры: {string.Join(' ', args)}");
        }
    }

    private static void ShowHelp()
    {
        Console.WriteLine("Операции с изображениями в терминале.");
        Console.WriteLine();
        Console.WriteLine("Запуск: imgview <команда>");
        Console.WriteLine();
        foreach (var (usage, description) in Help)
        {
            Console.WriteLine($"  {usage,-54}{description}");
        }

        Console.WriteLine();
        Console.WriteLine("Просмотр в окне — отдельное приложение imgview-gui, его параметры и клавиши: imgview-gui --help");
    }

    /// <summary>Запускает графическое приложение и не ждёт, пока его закроют.</summary>
    private static void Open(string path)
    {
        ImageFolder.Open(path); // об ошибке в пути лучше сообщить здесь, а не в новом окне

        // Установленные программы лежат рядом, а при запуске из исходников — в папках своих проектов.
        var application = Path.Combine(
            AppContext.BaseDirectory.Replace("ImageViewer.Cli", "ImageViewer.Desktop"),
            OperatingSystem.IsWindows() ? "imgview-gui.exe" : "imgview-gui");
        if (!File.Exists(application))
        {
            throw new FileNotFoundException($"Не найдено графическое приложение: {application}");
        }

        var storage = ViewerStorage.Default;
        string[] state = storage.LoadLastState() is null ? [] : ["--state", storage.LastStatePath];
        Process.Start(application, [path, .. state]).Dispose();
    }

    private static void List(ViewerOptions options)
    {
        var settings = options.ApplyTo(new ViewerSettings());
        var folder = ImageFolder.Open(options.Path ?? ".", settings.Sort, settings.SortDescending);
        var reader = new ImageFileInfoReader();
        Console.WriteLine($"{folder.DirectoryPath}: изображений — {folder.Items.Count}");
        for (var i = 0; i < folder.Items.Count; i++)
        {
            var item = folder.Items[i];
            string details;
            try
            {
                var info = reader.Read(item.FilePath);
                details = $"{info.Format,-5} {info.Size.Width,6} x {info.Size.Height,-6} {InfoLine.FormatMegapixels(info.Size),10}";
            }
            catch (ImageDecodeException)
            {
                details = "не удалось прочитать";
            }

            Console.WriteLine($"{i + 1,4}  {item.FileName,-34} {details} {InfoLine.FormatKilobytes(item.FileSize),12}");
        }
    }

    /// <summary>Открывает файл. Папку не принимает: команда молча взяла бы из неё первое изображение.</summary>
    private static ImageFolder OpenFile(string path) => Directory.Exists(path)
        ? throw new CommandLineException($"Нужен файл, а не папка: {path}")
        : ImageFolder.Open(path);

    private static void ShowInfo(string path)
    {
        var folder = OpenFile(path);
        var info = new ImageFileInfoReader().Read(folder.Current!.FilePath);
        Print("Имя файла", $"{folder.Current.FileName}  [ {folder.CurrentIndex + 1} / {folder.Items.Count} ]");
        Print("Путь", folder.DirectoryPath);
        Print("Тип", $"{info.Format} — {info.FormatDescription}, {info.ColorSpace}");
        if (info.Compression is { } compression)
        {
            Print("Сжатие", info.JpegQuality is { } quality ? $"{compression}, качество ≈ {quality}" : compression);
        }

        Print("Размер", InfoLine.FormatKilobytes(info.FileSize));
        Print("Дата и время", info.Modified.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
        Print("Атрибуты", $"{info.Size.Width} x {info.Size.Height} ({InfoLine.FormatMegapixels(info.Size)})  {info.BitsPerPixel} bit");
        if (info.Dpi is { } dpi)
        {
            Print("DPI", string.Create(CultureInfo.InvariantCulture, $"{dpi.X:0} x {dpi.Y:0}"));
        }

        if (info.Comment is { } comment)
        {
            Print("Комментарий", comment);
        }

        Console.WriteLine();
        Console.WriteLine(info.Exif.Count == 0 ? "В файле нет EXIF." : "EXIF");
        foreach (var (name, value) in info.Exif)
        {
            Print(name, value);
        }

        static void Print(string name, string value) => Console.WriteLine($"  {name + ":",-24}{value}");
    }

    private static void ShowHistogram(string path)
    {
        const int columns = 64;
        const int rows = 12;
        using var image = new MagickImageDecoder().Decode(path);
        var histogram = image.ComputeHistogram();
        var bars = histogram.Luminance.Chunk(Histogram.BinCount / columns).Select(bins => bins.Sum()).ToArray();
        var peak = bars.Max();
        for (var row = rows; row > 0; row--)
        {
            Console.WriteLine("  │" + string.Concat(bars.Select(bar => bar * rows >= peak * (row - 0.5) ? '█' : ' ')));
        }

        Console.WriteLine("  └" + new string('─', columns));
        Console.WriteLine($"   0{"яркость",columns / 2}{"255",(columns / 2) - 1}");
        Console.WriteLine($"  Средняя яркость: {histogram.MeanLuminance.ToString("0", CultureInfo.InvariantCulture)} из 255");
    }

    private static void Delete(string path, IFileRemover remover, string result)
    {
        var deleted = OpenFile(path).DeleteCurrent(remover);
        Console.WriteLine($"Файл {deleted.FileName} {result}");
    }

    /// <summary>Листает папку как пользователь, который смотрит каждый снимок по полсекунды.</summary>
    private static async Task BenchAsync(ViewerOptions options)
    {
        var path = options.Path ?? throw new CommandLineException("Укажите папку с изображениями.");
        var settings = options.ApplyTo(new ViewerSettings());
        ImageFolder.Open(path); // об ошибке в пути сообщаем до заголовка таблицы
        Console.WriteLine($"{"",-18}{"среднее, мс",14}{"худшее, мс",14}{"из кэша",12}{"пик памяти, МБ",18}");
        await MeasureAsync("без предзагрузки", settings with { PreloadRadius = 0 });
        await MeasureAsync("с предзагрузкой", settings with { PreloadRadius = Math.Max(1, settings.PreloadRadius) });
        Console.WriteLine($"Лимит памяти: {settings.MemoryLimitMb} МБ");

        async Task MeasureAsync(string name, ViewerSettings current)
        {
            using var engine = new ViewerEngine(new MagickImageDecoder(), current);
            await engine.OpenAsync(path);
            List<double> delays = [];
            while (engine.CurrentIndex < engine.Count - 1)
            {
                await Task.Delay(500);
                var start = Stopwatch.GetTimestamp();
                await engine.NavigateAsync(NavigationTarget.Next);
                delays.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
            }

            var cache = engine.CacheStatistics;
            var average = delays.Count == 0 ? 0 : delays.Average();
            var worst = delays.Count == 0 ? 0 : delays.Max();
            Console.WriteLine(string.Create(
                CultureInfo.InvariantCulture,
                $"{name,-18}{average,14:0.0}{worst,14:0.0}{$"{cache.Hits} / {delays.Count}",12}{cache.PeakBytes / MegaByte,18}"));
        }
    }
}
