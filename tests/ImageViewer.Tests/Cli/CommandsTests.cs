using ImageViewer.Cli;
using ImageViewer.Core.CommandLine;

namespace ImageViewer.Tests.Cli;

public sealed class CommandsTests : IDisposable
{
    private readonly TestImages _images = new();

    public void Dispose() => _images.Dispose();

    [Theory]
    [InlineData("info")]
    [InlineData("rename", "new")]
    [InlineData("delete", "--permanent")]
    public async Task FileCommandsRejectFolder(string command, params string[] rest)
    {
        _images.Add("a.png");

        await Assert.ThrowsAsync<CommandLineException>(() => Commands.RunAsync([command, _images.Directory, .. rest]));

        Assert.Equal([_images.PathOf("a.png")], Directory.GetFiles(_images.Directory));
    }

    [Fact]
    public async Task DeleteRemovesOnlyGivenFile()
    {
        _images.Add("a.png");
        _images.Add("b.png");

        Assert.Equal(0, await Commands.RunAsync(["delete", _images.PathOf("b.png"), "--permanent"]));

        Assert.Equal([_images.PathOf("a.png")], Directory.GetFiles(_images.Directory));
    }
}
