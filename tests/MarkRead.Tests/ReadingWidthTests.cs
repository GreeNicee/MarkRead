using MarkRead.Core;
using Xunit;

namespace MarkRead.Tests;

public sealed class ReadingWidthTests
{
    [Theory]
    [InlineData(2752, ReaderWidth.Comfortable, 85, 742)]
    [InlineData(2752, ReaderWidth.Wide, 85, 2150.4)]
    [InlineData(2752, ReaderWidth.Full, 85, 2688)]
    [InlineData(2752, ReaderWidth.Custom, 30, 806.4)]
    [InlineData(2752, ReaderWidth.Custom, 65, 1747.2)]
    [InlineData(2752, ReaderWidth.Custom, 100, 2688)]
    [InlineData(560, ReaderWidth.Custom, 65, 360)]
    [InlineData(440, ReaderWidth.Full, 100, 413.6)]
    [InlineData(440, ReaderWidth.Wide, 100, 413.6)]
    [InlineData(320, ReaderWidth.Custom, 30, 296)]
    public void UsesViewportMinusGutters(double viewport, ReaderWidth mode, int percent, double expected)
    {
        Assert.Equal(expected, ReadingWidth.Column(viewport, mode, percent), precision: 3);
    }

    [Fact]
    public void OldPreferencesKeepExistingValuesAndGainReadingDefaults()
    {
        var path = Path.Combine(AppContext.BaseDirectory, $"legacy-{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(path, """
                {
                  "Theme": "Dark", "Network": "Ask", "FontSize": 20,
                  "Window": { "DisplayName": "secondary", "WorkX": -120, "WorkY": -100,
                              "Left": 10, "Top": 10, "Width": 820, "Height": 600, "Maximized": true }
                }
                """);
            var store = new SettingsStore(path);
            var upgraded = store.Read();
            Assert.Equal(ReaderTheme.Dark, upgraded.Theme);
            Assert.Equal(NetworkMode.Ask, upgraded.Network);
            Assert.Equal(20, upgraded.FontSize);
            Assert.Equal(new WindowSnapshot("secondary", -120, -100, 10, 10, 820, 600, true), upgraded.Window);
            Assert.Equal(ReaderWidth.Comfortable, upgraded.WidthMode);
            Assert.Equal(85, upgraded.CustomWidthPercent);
            Assert.Equal(155, upgraded.LineHeightPercent);
            Assert.False(upgraded.WrapCode);
            Assert.False(upgraded.CodeLineNumbers);
            Assert.Equal(ReaderAccent.Teal, upgraded.Accent);

            var edited = upgraded with { WidthMode = ReaderWidth.Custom, CustomWidthPercent = 65,
                LineHeightPercent = 185, FontSize = 26, WrapCode = true, Accent = ReaderAccent.Plum, CodeLineNumbers = true };
            Assert.True(store.Save(edited));
            Assert.Equal(edited, store.Read());
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void BoundsValuesRestoredFromDisk()
    {
        var settings = new ReaderSettings(FontSize: 45, CustomWidthPercent: 5, LineHeightPercent: 300).Normalize();
        Assert.Equal(32, settings.FontSize);
        Assert.Equal(30, settings.CustomWidthPercent);
        Assert.Equal(200, settings.LineHeightPercent);
    }
}
