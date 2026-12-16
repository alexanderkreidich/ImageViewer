using ImageMagick;

namespace ImageViewer.Tests;

/// <summary>Временная папка с тестовыми изображениями. Удаляется после теста.</summary>
public sealed class TestImages : IDisposable
{
    public string Directory { get; } = System.IO.Directory.CreateTempSubdirectory("imgview-test-").FullName;

    public string PathOf(string name) => Path.Combine(Directory, name);

    /// <summary>Создаёт изображение из четырёх квадрантов: красный и зелёный сверху, синий и белый снизу.</summary>
    public string Add(string name, uint width = 120, uint height = 80, Action<MagickImage>? configure = null)
    {
        using var image = new MagickImage(MagickColors.White, width, height);
        Fill(MagickColors.Red, 0, 0);
        Fill(MagickColors.Lime, (int)width / 2, 0);
        Fill(MagickColors.Blue, 0, (int)height / 2);
        image.Quality = 95;
        configure?.Invoke(image);
        image.Write(PathOf(name));
        return PathOf(name);

        void Fill(MagickColor color, int x, int y)
        {
            using var quadrant = new MagickImage(color, width / 2, height / 2);
            image.Composite(quadrant, x, y, CompositeOperator.Over);
        }
    }

    public string AddText(string name, string text)
    {
        File.WriteAllText(PathOf(name), text);
        return PathOf(name);
    }

    public void Dispose() => System.IO.Directory.Delete(Directory, recursive: true);
}
