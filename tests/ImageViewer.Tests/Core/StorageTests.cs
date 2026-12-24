using ImageViewer.Core.Imaging;
using ImageViewer.Core.Navigation;
using ImageViewer.Core.Storage;
using ImageViewer.Core.Viewing;

namespace ImageViewer.Tests.Core;

public sealed class StorageTests : IDisposable
{
    private readonly TestImages _files = new();

    public void Dispose() => _files.Dispose();

    [Fact]
    public void SettingsSurviveRestart()
    {
        var settings = new ViewerSettings { Theme = AppTheme.Light, Background = "#202020", MemoryLimitMb = 512 };

        new ViewerStorage(_files.Directory).SaveSettings(settings);

        Assert.Equal(settings, new ViewerStorage(_files.Directory).LoadSettings());
    }

    [Fact]
    public void DamagedSettingsFallBackToDefaults()
    {
        _files.AddText("settings.json", "{ это не json");
        Assert.Equal(new ViewerSettings(), new ViewerStorage(_files.Directory).LoadSettings());

        _files.AddText("settings.json", """{ "Background": "red", "MemoryLimitMb": -1 }""");
        var settings = new ViewerStorage(_files.Directory).LoadSettings();
        Assert.Equal("#000000", settings.Background);
        Assert.Equal(64, settings.MemoryLimitMb);
    }

    [Fact]
    public void InfoLineMatchesExampleFromAssignment()
    {
        var entry = new ImageEntry("/photos/img20241211_656.jpg", 41_582 * 1024L, default);

        var info = InfoLine.Create(entry, new ImageSize(14032, 10062), index: 46, count: 294, scale: 0.15);

        Assert.Equal(new InfoLine("img20241211_656.jpg", "14032 × 10062\u2003141.19 MP\u200341 582 KB", "47 / 294", "15%"), info);
    }
}
