namespace ImageViewer.Core.Storage;

/// <summary>Хранит настройки и последнее состояние в папке данных пользователя.</summary>
public sealed class ViewerStorage(string directory)
{
    private readonly string _settingsPath = Path.Combine(directory, "settings.json");

    /// <summary>Хранилище в стандартной папке операционной системы.</summary>
    public static ViewerStorage Default { get; } = new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ImageViewer"));

    /// <summary>Файл, в который приложение при закрытии записывает своё состояние.</summary>
    public string LastStatePath { get; } = Path.Combine(directory, "last-state" + ViewerState.FileExtension);

    /// <summary>Повреждённый файл настроек не должен мешать запуску, поэтому берём значения по умолчанию.</summary>
    public ViewerSettings LoadSettings() => (TryLoad<ViewerSettings>(_settingsPath) ?? new ViewerSettings()).Normalize();

    public void SaveSettings(ViewerSettings settings) => JsonFile.Save(_settingsPath, settings);

    public ViewerState? LoadLastState() => TryLoad<ViewerState>(LastStatePath);

    public void SaveLastState(ViewerState state) => JsonFile.Save(LastStatePath, state);

    private static T? TryLoad<T>(string path)
        where T : class
    {
        try
        {
            return File.Exists(path) ? JsonFile.Load<T>(path) : null;
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
