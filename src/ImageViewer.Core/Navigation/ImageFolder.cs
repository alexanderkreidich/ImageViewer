using System.Globalization;
using System.Text;
using ImageViewer.Core.Imaging;

namespace ImageViewer.Core.Navigation;

/// <summary>Список изображений одной папки и текущая позиция в нём.</summary>
public sealed class ImageFolder
{
    /// <summary>Сравнивает имена так, как их читает человек: «фото2» идёт раньше «фото10».</summary>
    private static readonly StringComparer NameComparer = StringComparer.Create(
        CultureInfo.GetCultureInfo("ru-RU"), CompareOptions.IgnoreCase | CompareOptions.NumericOrdering);

    private List<ImageEntry> _items = [];

    private ImageFolder(string directoryPath, SortOrder sort, bool descending)
    {
        DirectoryPath = directoryPath;
        Sort = sort;
        Descending = descending;
    }

    /// <summary>Изменился текущий файл, его номер или состав папки.</summary>
    public event EventHandler? Changed;

    public string DirectoryPath { get; }

    public SortOrder Sort { get; private set; }

    public bool Descending { get; private set; }

    public IReadOnlyList<ImageEntry> Items => _items;

    /// <summary>Индекс текущего файла или −1, если папка пуста.</summary>
    public int CurrentIndex { get; private set; } = -1;

    public ImageEntry? Current => CurrentIndex >= 0 ? _items[CurrentIndex] : null;

    /// <summary>Открывает папку. Если передан файл, он становится текущим.</summary>
    public static ImageFolder Open(string path, SortOrder sort = SortOrder.Name, bool descending = false)
    {
        var fullPath = Path.GetFullPath(path);
        if (Directory.Exists(fullPath))
        {
            var folder = new ImageFolder(fullPath, sort, descending);
            folder.Reload(currentName: null);
            return folder;
        }

        if (!File.Exists(fullPath))
        {
            throw new FileNotFoundException($"Файл или папка не найдены: {fullPath}", fullPath);
        }

        if (!ImageFormats.IsSupported(fullPath))
        {
            throw new NotSupportedException(
                $"Формат файла «{Path.GetFileName(fullPath)}» не поддерживается. "
                + $"Поддерживаются: {string.Join(", ", ImageFormats.Extensions)}");
        }

        var parent = new ImageFolder(Path.GetDirectoryName(fullPath)!, sort, descending);
        parent.Reload(Path.GetFileName(fullPath));
        return parent;
    }

    /// <summary>Меняет текущий файл. Возвращает false, если двигаться некуда.</summary>
    public bool Move(NavigationTarget target, bool wrapAround = false)
    {
        var last = _items.Count - 1;
        var index = target switch
        {
            NavigationTarget.First => 0,
            NavigationTarget.Last => last,
            NavigationTarget.Previous => CurrentIndex - 1,
            NavigationTarget.Next => CurrentIndex + 1,
            _ => throw new ArgumentOutOfRangeException(nameof(target)),
        };
        if (wrapAround)
        {
            index = index < 0 ? last : index > last ? 0 : index;
        }

        if (index < 0 || index > last || index == CurrentIndex)
        {
            return false;
        }

        CurrentIndex = index;
        OnChanged();
        return true;
    }

    /// <summary>Перечитывает папку с диска и по возможности сохраняет текущий файл.</summary>
    public void Refresh()
    {
        Reload(Current?.FileName);
        OnChanged();
    }

    public void SortBy(SortOrder sort, bool descending)
    {
        Sort = sort;
        Descending = descending;
        SortItems(Current);
        OnChanged();
    }

    /// <summary>Переименовывает текущий файл. Если расширение не указано, остаётся прежнее.</summary>
    public ImageEntry RenameCurrent(string newName)
    {
        var current = Current ?? throw new InvalidOperationException("В папке нет изображений.");
        newName = newName.Trim();
        if (newName.Length == 0 || newName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || newName.StartsWith('.'))
        {
            throw new ArgumentException($"Недопустимое имя файла: «{newName}».", nameof(newName));
        }

        if (!ImageFormats.IsSupported(newName))
        {
            newName += Path.GetExtension(current.FileName);
        }

        if (newName == current.FileName)
        {
            return current;
        }

        var target = Path.Combine(DirectoryPath, newName);
        var changesOnlyCase = SameName(newName, current.FileName, StringComparison.OrdinalIgnoreCase);
        if (!changesOnlyCase && (File.Exists(target) || Directory.Exists(target)))
        {
            throw new IOException($"Файл «{newName}» уже существует.");
        }

        File.Move(current.FilePath, target);
        var renamed = ImageEntry.From(new FileInfo(target));
        _items[CurrentIndex] = renamed;
        SortItems(renamed);
        OnChanged();
        return renamed;
    }

    /// <summary>Удаляет текущий файл. Текущим становится следующий, а в конце списка — предыдущий.</summary>
    public ImageEntry DeleteCurrent(IFileRemover remover)
    {
        var current = Current ?? throw new InvalidOperationException("В папке нет изображений.");
        remover.Remove(current.FilePath);
        _items.RemoveAt(CurrentIndex);
        CurrentIndex = Math.Min(CurrentIndex, _items.Count - 1);
        OnChanged();
        return current;
    }

    private void Reload(string? currentName)
    {
        var previousIndex = CurrentIndex;

        // Скрытый файл, который открыли по имени, в списке нужен: иначе текущим стал бы чужой файл.
        _items = [.. new DirectoryInfo(DirectoryPath).EnumerateFiles()
            .Where(file => ImageFormats.IsSupported(file.Name)
                && (!file.Attributes.HasFlag(FileAttributes.Hidden)
                    || SameName(file.Name, currentName ?? "", StringComparison.OrdinalIgnoreCase)))
            .Select(ImageEntry.From)];
        _items.Sort(Compare);

        CurrentIndex = currentName is null ? -1 : FindIndex(currentName);
        if (CurrentIndex < 0)
        {
            CurrentIndex = Math.Min(Math.Max(previousIndex, 0), _items.Count - 1);
        }
    }

    private void SortItems(ImageEntry? current)
    {
        _items.Sort(Compare);
        CurrentIndex = current is null ? -1 : _items.IndexOf(current);
    }

    private int Compare(ImageEntry left, ImageEntry right)
    {
        var result = Sort switch
        {
            SortOrder.Date => left.Modified.CompareTo(right.Modified),
            SortOrder.Size => left.FileSize.CompareTo(right.FileSize),
            SortOrder.Type => string.Compare(
                Path.GetExtension(left.FileName), Path.GetExtension(right.FileName), StringComparison.OrdinalIgnoreCase),
            _ => 0,
        };
        if (result == 0)
        {
            result = NameComparer.Compare(left.FileName, right.FileName);
        }

        if (result == 0)
        {
            result = string.CompareOrdinal(left.FileName, right.FileName);
        }

        return Descending ? -result : result;
    }

    private int FindIndex(string name)
    {
        var exact = _items.FindIndex(item => SameName(item.FileName, name, StringComparison.Ordinal));
        return exact >= 0
            ? exact
            : _items.FindIndex(item => SameName(item.FileName, name, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>macOS хранит «й» как одну букву или как «и» со знаком, поэтому имена сначала нормализуем.</summary>
    private static bool SameName(string left, string right, StringComparison comparison) =>
        string.Equals(left.Normalize(NormalizationForm.FormC), right.Normalize(NormalizationForm.FormC), comparison);

    private void OnChanged() => Changed?.Invoke(this, EventArgs.Empty);
}
