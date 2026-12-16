using ImageViewer.Core.CommandLine;
using ImageViewer.Core.Navigation;
using ImageViewer.Core.Storage;
using ImageViewer.Core.Viewing;

namespace ImageViewer.Tests.Core;

public sealed class CommandLineTests
{
    [Fact]
    public void OptionsOverrideSavedSettings()
    {
        var options = ViewerOptions.Parse(
            ["фото.jpg", "--windowed", "--theme", "light", "--sort", "date", "--desc", "--memory", "256", "--preload", "0"]);

        var settings = options.ApplyTo(new ViewerSettings { InfoColor = "#123456" });

        Assert.Equal("фото.jpg", options.Path);
        Assert.False(settings.FullScreen);
        Assert.Equal(AppTheme.Light, settings.Theme);
        Assert.Equal((SortOrder.Date, true), (settings.Sort, settings.SortDescending));
        Assert.Equal((256, 0), (settings.MemoryLimitMb, settings.PreloadRadius));
        Assert.Equal("#123456", settings.InfoColor);
    }

    [Fact]
    public void ZoomAcceptsModeOrPercent()
    {
        Assert.Equal(ZoomMode.FitWidth, ViewerOptions.Parse(["--zoom", "width"]).ApplyTo(new ViewerSettings()).OpenZoomMode);
        Assert.Equal(1.5, ViewerOptions.Parse(["--zoom", "150%"]).Scale);
    }

    [Theory]
    [InlineData("--unknown")]
    [InlineData("--theme")]
    [InlineData("--theme", "pink")]
    [InlineData("--background", "red")]
    [InlineData("--memory", "-5")]
    [InlineData("--zoom", "big")]
    [InlineData("a.jpg", "b.jpg")]
    public void RejectsInvalidArguments(params string[] arguments) =>
        Assert.Throws<CommandLineException>(() => ViewerOptions.Parse(arguments));

    [Fact]
    public void HelpListsEveryOption()
    {
        var help = ViewerOptions.HelpText();

        Assert.All(ViewerOptions.All, option => Assert.Contains(option.Usage, help));
    }
}
