using System.Globalization;
using ImageMagick;

namespace ImageViewer.Core.Metadata;

/// <summary>Переводит теги EXIF в понятные подписи и значения.</summary>
internal static class ExifFormatter
{
    private const int MaxValueLength = 200;

    private static readonly CultureInfo Culture = CultureInfo.InvariantCulture;

    /// <summary>Основные теги в порядке показа. Остальные идут после них под своими именами.</summary>
    private static readonly (ExifTag Tag, string Name, Func<object, string> Format)[] KnownTags =
    [
        (ExifTag.Make, "Фирма", Text),
        (ExifTag.Model, "Камера", Text),
        (ExifTag.LensModel, "Объектив", Text),
        (ExifTag.Software, "Программа", Text),
        (ExifTag.DateTimeOriginal, "Дата съёмки", Date),
        (ExifTag.ExposureTime, "Выдержка", Exposure),
        (ExifTag.FNumber, "Диафрагма", value => "f/" + Number(value)),
        (ExifTag.ISOSpeedRatings, "ISO", Text),
        (ExifTag.ExposureBiasValue, "Экспокоррекция", value => Number(value) + " EV"),
        (ExifTag.FocalLength, "Фокусное расстояние", value => Number(value) + " мм"),
        (ExifTag.ExposureProgram, "Режим съёмки", Lookup(
            "Не задан", "Ручной", "Программный", "Приоритет диафрагмы", "Приоритет выдержки",
            "Творческий", "Спорт", "Портрет", "Пейзаж")),
        (ExifTag.MeteringMode, "Замер экспозиции", Lookup(
            "Неизвестно", "Средний", "Центровзвешенный", "Точечный", "Мультиточечный", "Матричный", "Частичный")),
        (ExifTag.Flash, "Вспышка", value => (Convert.ToInt32(value, Culture) & 1) == 1 ? "Сработала" : "Не сработала"),
        (ExifTag.WhiteBalance, "Баланс белого", Lookup("Авто", "Ручной")),
        (ExifTag.Orientation, "Ориентация", Lookup(
            "Не задана", "Обычная", "Отражена по горизонтали", "Повёрнута на 180°", "Отражена по вертикали",
            "Отражена и повёрнута на 270° по часовой", "Повёрнута на 90° по часовой",
            "Отражена и повёрнута на 90° по часовой", "Повёрнута на 270° по часовой")),
        (ExifTag.ImageDescription, "Описание", Text),
        (ExifTag.Artist, "Автор", Text),
        (ExifTag.Copyright, "Авторские права", Text),
    ];

    private static readonly HashSet<ExifTag> HandledTags =
    [
        .. KnownTags.Select(known => known.Tag),
        ExifTag.GPSLatitude, ExifTag.GPSLatitudeRef, ExifTag.GPSLongitude, ExifTag.GPSLongitudeRef,
    ];

    public static IReadOnlyList<ExifItem> Format(IExifProfile profile)
    {
        var values = profile.Values.DistinctBy(value => value.Tag).ToDictionary(value => value.Tag, value => value.GetValue());
        List<ExifItem> items = [];

        foreach (var (tag, name, format) in KnownTags)
        {
            if (values.TryGetValue(tag, out var value))
            {
                Add(name, format(value));
            }
        }

        if (Coordinate(values, ExifTag.GPSLatitude, ExifTag.GPSLatitudeRef) is { } latitude
            && Coordinate(values, ExifTag.GPSLongitude, ExifTag.GPSLongitudeRef) is { } longitude)
        {
            Add("GPS", $"{latitude}, {longitude}");
        }

        // Массивы байтов — это служебные данные производителя, показывать их нет смысла.
        foreach (var (tag, value) in values.Where(pair => !HandledTags.Contains(pair.Key) && pair.Value is not byte[]))
        {
            Add(tag.ToString() ?? "", Text(value));
        }

        return items;

        void Add(string name, string value)
        {
            if (value.Length > 0)
            {
                items.Add(new ExifItem(name, value));
            }
        }
    }

    private static string Text(object value)
    {
        var text = value switch
        {
            string single => single,
            Rational or SignedRational => Number(value),
            Array array => string.Join(", ", array.Cast<object>().Select(Text)),
            _ => Convert.ToString(value, Culture) ?? "",
        };
        text = text.Trim('\0', ' ');
        return text.Length <= MaxValueLength ? text : text[..MaxValueLength] + "…";
    }

    private static string Number(object value) => ToDouble(value).ToString("0.##", Culture);

    private static string Exposure(object value)
    {
        var seconds = ToDouble(value);
        return seconds is > 0 and < 0.3
            ? $"1/{Math.Round(1 / seconds).ToString(Culture)} с"
            : $"{seconds.ToString("0.#", Culture)} с";
    }

    private static string Date(object value)
    {
        var text = Text(value);
        return DateTime.TryParseExact(text, "yyyy:MM:dd HH:mm:ss", Culture, DateTimeStyles.None, out var date)
            ? date.ToString("yyyy-MM-dd HH:mm:ss", Culture)
            : text;
    }

    private static Func<object, string> Lookup(params string[] names) => value =>
    {
        var index = Convert.ToInt32(value, Culture);
        return index >= 0 && index < names.Length ? names[index] : index.ToString(Culture);
    };

    private static string? Coordinate(Dictionary<ExifTag, object> values, ExifTag tag, ExifTag referenceTag)
    {
        if (values.GetValueOrDefault(tag) is not Rational[] { Length: 3 } parts)
        {
            return null;
        }

        var degrees = parts[0].ToDouble() + (parts[1].ToDouble() / 60) + (parts[2].ToDouble() / 3600);
        var reference = values.GetValueOrDefault(referenceTag) is { } value ? Text(value) : "";
        return $"{degrees.ToString("0.000000", Culture)}° {reference}".TrimEnd();
    }

    private static double ToDouble(object value) => value switch
    {
        Rational rational => rational.ToDouble(),
        SignedRational rational => rational.ToDouble(),
        _ => Convert.ToDouble(value, Culture),
    };
}
