using System.Text;
using ImageViewer.Core.Navigation;

namespace ImageViewer.Tests.Core;

public sealed class ImageFolderTests : IDisposable
{
    private readonly TestImages _images = new();

    public void Dispose() => _images.Dispose();

    [Fact]
    public void ListsOnlyImagesInNaturalOrderAndSelectsGivenFile()
    {
        var folder = Open("img2.jpg", "img10.jpg", "img2.jpg", "IMG1.PNG", "notes.txt", ".hidden.jpg");

        Assert.Equal(["IMG1.PNG", "img2.jpg", "img10.jpg"], Names(folder));
        Assert.Equal(1, folder.CurrentIndex);
    }

    [Fact]
    public void HiddenFileOpenedByNameBecomesCurrent()
    {
        var folder = Open(".hidden.jpg", "a.jpg", ".hidden.jpg", ".other.jpg");

        Assert.Equal([".hidden.jpg", "a.jpg"], Names(folder));
        Assert.Equal(".hidden.jpg", folder.Current!.FileName);
    }

    [Fact]
    public void MovesWithinFolderAndStopsAtEdges()
    {
        var folder = Open("a.jpg", "a.jpg", "b.jpg", "c.jpg");

        Assert.False(folder.Move(NavigationTarget.Previous));
        Assert.True(folder.Move(NavigationTarget.Next));
        Assert.Equal("b.jpg", folder.Current!.FileName);
        Assert.True(folder.Move(NavigationTarget.Last));
        Assert.Equal("c.jpg", folder.Current.FileName);
        Assert.False(folder.Move(NavigationTarget.Next));
        Assert.True(folder.Move(NavigationTarget.Next, wrapAround: true));
        Assert.Equal("a.jpg", folder.Current.FileName);
        Assert.True(folder.Move(NavigationTarget.Previous, wrapAround: true));
        Assert.True(folder.Move(NavigationTarget.First));
        Assert.Equal(0, folder.CurrentIndex);
    }

    [Fact]
    public void RenameKeepsExtensionAndCurrentFile()
    {
        var folder = Open("a.jpg", "a.jpg", "b.jpg", "c.jpg");

        folder.RenameCurrent("z");

        Assert.Equal(["b.jpg", "c.jpg", "z.jpg"], Names(folder));
        Assert.Equal("z.jpg", folder.Current!.FileName);
        Assert.True(File.Exists(_images.PathOf("z.jpg")));
        Assert.False(File.Exists(_images.PathOf("a.jpg")));
    }

    [Fact]
    public void RenameCanChangeOnlyLetterCase()
    {
        var folder = Open("a.jpg", "a.jpg");

        folder.RenameCurrent("A.jpg");

        Assert.Equal("A.jpg", Path.GetFileName(Directory.GetFiles(_images.Directory).Single()));
    }

    [Theory]
    [InlineData("b.jpg")]
    [InlineData("b")]
    public void RenameDoesNotOverwriteAnotherFile(string name)
    {
        var folder = Open("a.jpg", "a.jpg", "b.jpg");

        Assert.Throws<IOException>(() => folder.RenameCurrent(name));

        Assert.Equal("b.jpg", File.ReadAllText(_images.PathOf("b.jpg")));
        Assert.Equal("a.jpg", folder.Current!.FileName);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("../a.jpg")]
    public void RenameRejectsInvalidName(string name)
    {
        var folder = Open("a.jpg", "a.jpg");

        Assert.Throws<ArgumentException>(() => folder.RenameCurrent(name));
    }

    [Fact]
    public void DeleteSelectsNextFileAndThenPrevious()
    {
        var folder = Open("b.jpg", "a.jpg", "b.jpg", "c.jpg");
        var remover = new PermanentFileRemover();

        folder.DeleteCurrent(remover);
        Assert.Equal("c.jpg", folder.Current!.FileName);
        folder.DeleteCurrent(remover);
        Assert.Equal("a.jpg", folder.Current!.FileName);
        folder.DeleteCurrent(remover);
        Assert.Null(folder.Current);

        Assert.Empty(Directory.GetFiles(_images.Directory));
    }

    [Fact]
    public void FailedDeleteLeavesFileInList()
    {
        var folder = Open("a.jpg", "a.jpg", "b.jpg");

        Assert.Throws<IOException>(() => folder.DeleteCurrent(new FailingRemover()));

        Assert.Equal("a.jpg", folder.Current!.FileName);
    }

    [Fact]
    public void RefreshFindsNewFilesAndKeepsCurrent()
    {
        var folder = Open("b.jpg", "b.jpg");
        _images.AddText("a.jpg", "");

        folder.Refresh();

        Assert.Equal(["a.jpg", "b.jpg"], Names(folder));
        Assert.Equal("b.jpg", folder.Current!.FileName);
    }

    [Fact]
    public void SortsBySizeDescending()
    {
        _images.AddText("small.jpg", "1");
        _images.AddText("big.jpg", "12345");

        var folder = ImageFolder.Open(_images.Directory, SortOrder.Size, descending: true);

        Assert.Equal(["big.jpg", "small.jpg"], Names(folder));
    }

    [Fact]
    public void FindsCyrillicNameInAnyUnicodeForm()
    {
        _images.AddText("а.jpg", "");
        _images.AddText("йод.jpg".Normalize(NormalizationForm.FormD), "");

        var folder = ImageFolder.Open(_images.PathOf("йод.jpg".Normalize(NormalizationForm.FormD)));
        Assert.Equal(1, folder.CurrentIndex);

        if (OperatingSystem.IsMacOS())
        {
            folder = ImageFolder.Open(_images.PathOf("йод.jpg".Normalize(NormalizationForm.FormC)));
            Assert.Equal(1, folder.CurrentIndex);
        }
    }

    [Fact]
    public void ExplainsWhyPathCannotBeOpened()
    {
        Assert.Throws<FileNotFoundException>(() => ImageFolder.Open(_images.PathOf("none.jpg")));
        Assert.Throws<NotSupportedException>(() => ImageFolder.Open(_images.AddText("notes.txt", "")));
    }

    private ImageFolder Open(string current, params string[] files)
    {
        foreach (var file in files)
        {
            _images.AddText(file, file);
        }

        return ImageFolder.Open(_images.PathOf(current));
    }

    private static IEnumerable<string> Names(ImageFolder folder) => folder.Items.Select(item => item.FileName);

    private sealed class FailingRemover : IFileRemover
    {
        public void Remove(string path) => throw new IOException("Нет доступа");
    }
}
