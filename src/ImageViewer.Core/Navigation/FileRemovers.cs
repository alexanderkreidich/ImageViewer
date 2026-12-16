using System.Diagnostics;
using Microsoft.VisualBasic.FileIO;

namespace ImageViewer.Core.Navigation;

/// <summary>Способ удаления файла.</summary>
public interface IFileRemover
{
    void Remove(string path);
}

/// <summary>Удаляет файл безвозвратно.</summary>
public sealed class PermanentFileRemover : IFileRemover
{
    public void Remove(string path) => File.Delete(path);
}

/// <summary>Перемещает файл в корзину операционной системы.</summary>
public sealed class TrashFileRemover : IFileRemover
{
    public void Remove(string path)
    {
        if (OperatingSystem.IsWindows())
        {
            FileSystem.DeleteFile(path, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin);
        }
        else if (OperatingSystem.IsMacOS())
        {
            Run("/usr/bin/trash", path);
        }
        else
        {
            Run("gio", "trash", path);
        }
    }

    private static void Run(string program, params string[] arguments)
    {
        Process process;
        try
        {
            process = Process.Start(new ProcessStartInfo(program, arguments) { RedirectStandardError = true })!;
        }
        catch (System.ComponentModel.Win32Exception exception)
        {
            throw new IOException($"Корзина недоступна: не найдена программа {program}.", exception);
        }

        using (process)
        {
            var error = process.StandardError.ReadToEnd();
            process.WaitForExit();
            if (process.ExitCode != 0)
            {
                throw new IOException($"Не удалось переместить файл в корзину: {error.Trim()}");
            }
        }
    }
}
