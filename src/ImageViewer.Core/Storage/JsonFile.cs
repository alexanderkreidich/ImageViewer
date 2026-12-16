using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ImageViewer.Core.Storage;

/// <summary>Чтение и запись объектов в JSON-файл.</summary>
public static class JsonFile
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>Пишет во временный файл и переименовывает его, чтобы сбой не оставил половину файла.</summary>
    public static void Save<T>(string path, T value)
    {
        var fullPath = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        var temporary = fullPath + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(value, Options));
        File.Move(temporary, fullPath, overwrite: true);
    }

    /// <exception cref="InvalidDataException">Файл не является корректным JSON нужного вида.</exception>
    public static T Load<T>(string path)
    {
        try
        {
            return JsonSerializer.Deserialize<T>(File.ReadAllText(path), Options)
                ?? throw new InvalidDataException($"Файл «{Path.GetFileName(path)}» пуст.");
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException(
                $"Файл «{Path.GetFileName(path)}» повреждён или имеет другой формат.", exception);
        }
    }
}
