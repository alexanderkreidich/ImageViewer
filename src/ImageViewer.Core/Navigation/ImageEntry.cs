namespace ImageViewer.Core.Navigation;

/// <summary>Файл изображения в папке.</summary>
public sealed record ImageEntry(string FilePath, long FileSize, DateTime Modified)
{
    public string FileName => Path.GetFileName(FilePath);

    internal static ImageEntry From(FileInfo file) => new(file.FullName, file.Length, file.LastWriteTime);
}

/// <summary>Порядок файлов в папке.</summary>
public enum SortOrder
{
    Name,
    Date,
    Size,
    Type,
}

/// <summary>Куда перейти в папке.</summary>
public enum NavigationTarget
{
    First,
    Previous,
    Next,
    Last,
}
