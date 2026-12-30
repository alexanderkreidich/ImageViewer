using System.Globalization;
using System.Text;
using ImageViewer.Core.Commands;
using ImageViewer.Core.Imaging;
using ImageViewer.Core.Navigation;
using ImageViewer.Core.Storage;
using ImageViewer.Core.Viewing;

namespace ImageViewer.Core.CommandLine;

/// <summary>Ошибка в параметрах командной строки.</summary>
public sealed class CommandLineException(string message) : Exception(message);

/// <summary>Параметр командной строки.</summary>
/// <param name="Value">Подсказка значения. null — параметр без значения.</param>
public sealed record OptionInfo(string Name, string? Value, string Description)
{
    public required Func<ViewerOptions, string, ViewerOptions> Apply { get; init; }

    public string Usage => Value is null ? Name : $"{Name} {Value}";
}

/// <summary>Параметры запуска графического приложения.</summary>
public sealed record ViewerOptions
{
    private Func<ViewerSettings, ViewerSettings> _override = settings => settings;

    /// <summary>Изображение или папка. null — текущая папка.</summary>
    public string? Path { get; private init; }

    public string? StatePath { get; private init; }

    /// <summary>Начальный масштаб первого изображения, если он задан числом.</summary>
    public double? Scale { get; private init; }

    public bool Slideshow { get; private init; }

    public bool ShowHelp { get; private init; }

    public bool ShowVersion { get; private init; }

    /// <summary>Все параметры. Из этого списка строится и разбор, и справка.</summary>
    public static IReadOnlyList<OptionInfo> All { get; } =
    [
        new("--state", "<файл>", "открыть сохранённое состояние, а если указан и файл, показать его в том же виде")
        {
            Apply = (options, value) => options with { StatePath = value },
        },
        new("--zoom", "<режим>", "масштаб: auto, fit, width, height, actual или число процентов, например 150")
        {
            Apply = ApplyZoom,
        },
        new("--windowed", null, "открыть в окне, а не на весь экран")
        {
            Apply = (options, _) => options.With(settings => settings with { FullScreen = false }),
        },
        new("--fullscreen", null, "открыть на весь экран")
        {
            Apply = (options, _) => options.With(settings => settings with { FullScreen = true }),
        },
        new("--panel", null, "сразу показать панель атрибутов файла")
        {
            Apply = (options, _) => options.With(settings => settings with { ShowFilePanel = true }),
        },
        new("--theme", "<тема>", "тема: dark, light, system")
        {
            Apply = (options, value) =>
            {
                var theme = ParseEnum<AppTheme>("--theme", value);
                return options.With(settings => settings with { Theme = theme });
            },
        },
        new("--background", "<цвет>", "цвет фона в виде #RRGGBB")
        {
            Apply = (options, value) => ViewerSettings.IsColor(value)
                ? options.With(settings => settings with { Background = value })
                : throw new CommandLineException($"Параметр --background: «{value}» — не цвет вида #RRGGBB."),
        },
        new("--sort", "<порядок>", "порядок файлов: name, date, size, type")
        {
            Apply = (options, value) =>
            {
                var sort = ParseEnum<SortOrder>("--sort", value);
                return options.With(settings => settings with { Sort = sort });
            },
        },
        new("--desc", null, "обратный порядок файлов")
        {
            Apply = (options, _) => options.With(settings => settings with { SortDescending = true }),
        },
        new("--slideshow", "<секунды>", "запустить слайд-шоу с такой паузой")
        {
            Apply = (options, value) =>
            {
                var seconds = ParseNumber("--slideshow", value);
                return options.With(settings => settings with { SlideshowSeconds = seconds }) with { Slideshow = true };
            },
        },
        new("--preload", "<число>", "сколько соседних файлов загружать заранее с каждой стороны")
        {
            Apply = (options, value) =>
            {
                var radius = (int)ParseNumber("--preload", value, allowZero: true);
                return options.With(settings => settings with { PreloadRadius = radius });
            },
        },
        new("--memory", "<МБ>", "лимит памяти для изображений")
        {
            Apply = (options, value) =>
            {
                var limit = (int)ParseNumber("--memory", value);
                return options.With(settings => settings with { MemoryLimitMb = limit });
            },
        },
        new("--help", null, "показать эту справку") { Apply = (options, _) => options with { ShowHelp = true } },
        new("--version", null, "показать версию") { Apply = (options, _) => options with { ShowVersion = true } },
    ];

    /// <exception cref="CommandLineException">Параметр неизвестен или его значение неверно.</exception>
    public static ViewerOptions Parse(IReadOnlyList<string> arguments)
    {
        var options = new ViewerOptions();
        for (var i = 0; i < arguments.Count; i++)
        {
            var argument = arguments[i];
            if (!argument.StartsWith("--"))
            {
                options = options.Path is null
                    ? options with { Path = argument }
                    : throw new CommandLineException($"Лишний аргумент «{argument}»: можно открыть только один файл или папку.");
                continue;
            }

            var info = All.FirstOrDefault(option => option.Name == argument)
                ?? throw new CommandLineException($"Неизвестный параметр {argument}.");
            var value = "";
            if (info.Value is not null)
            {
                value = ++i < arguments.Count
                    ? arguments[i]
                    : throw new CommandLineException($"После {info.Name} нужно указать {info.Value}.");
            }

            options = info.Apply(options, value);
        }

        return options;
    }

    /// <summary>Накладывает параметры запуска на сохранённые настройки.</summary>
    public ViewerSettings ApplyTo(ViewerSettings settings) => _override(settings).Normalize();

    /// <summary>Справка по запуску для терминала.</summary>
    public static string HelpText()
    {
        var text = new StringBuilder()
            .AppendLine("Полноэкранный просмотр изображений с навигацией по папке.")
            .AppendLine()
            .AppendLine("Запуск: imgview-gui [файл или папка] [параметры]")
            .AppendLine("Без файла и папки открывается текущая папка.")
            .AppendLine()
            .AppendLine("Параметры:");
        foreach (var option in All)
        {
            text.AppendLine($"  {option.Usage,-24}{option.Description}");
        }

        text.AppendLine().AppendLine("Горячие клавиши:");
        foreach (var command in ViewerCommands.All)
        {
            text.AppendLine($"  {string.Join(", ", ViewerCommands.DisplayGestures(command)),-24}{command.Title}");
        }

        return text.AppendLine().Append("Форматы: ").AppendJoin(", ", ImageFormats.Extensions).ToString();
    }

    private ViewerOptions With(Func<ViewerSettings, ViewerSettings> change)
    {
        var previous = _override;
        return this with { _override = settings => change(previous(settings)) };
    }

    private static ViewerOptions ApplyZoom(ViewerOptions options, string value)
    {
        ZoomMode? mode = value.ToLowerInvariant() switch
        {
            "auto" => ZoomMode.Auto,
            "fit" => ZoomMode.Fit,
            "width" => ZoomMode.FitWidth,
            "height" => ZoomMode.FitHeight,
            "actual" => ZoomMode.ActualSize,
            _ => null,
        };
        return mode is { } known
            ? options.With(settings => settings with { OpenZoomMode = known })
            : options with { Scale = ParseNumber("--zoom", value.TrimEnd('%')) / 100 };
    }

    private static T ParseEnum<T>(string name, string value)
        where T : struct, Enum =>
        Enum.TryParse<T>(value, ignoreCase: true, out var result) && Enum.IsDefined(result)
            ? result
            : throw new CommandLineException(
                $"Параметр {name}: неизвестное значение «{value}». "
                + $"Допустимы: {string.Join(", ", Enum.GetNames<T>()).ToLowerInvariant()}.");

    private static double ParseNumber(string name, string value, bool allowZero = false) =>
        double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
            && double.IsFinite(number) && (number > 0 || (allowZero && number == 0))
            ? number
            : throw new CommandLineException($"Параметр {name}: неверное число «{value}».");
}
