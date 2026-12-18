using HandDeck.Core.Config;

namespace HandDeck.Tests;

public class AppearanceTests
{
    [Theory]
    [InlineData("dark", 0)]
    [InlineData("light", 5)]
    [InlineData("system", 2)]
    public void ValidAppearanceSurvivesNormalization(string theme, int accent)
    {
        var settings = new AppSettings { Theme = theme, AccentIndex = accent };
        settings.Normalize();
        Assert.Equal(theme, settings.Theme);
        Assert.Equal(accent, settings.AccentIndex);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(6)]
    public void UnknownAppearanceFallsBackToDefault(int accent)
    {
        var settings = new AppSettings { Theme = "unknown", AccentIndex = accent };
        settings.Normalize();
        Assert.Equal("dark", settings.Theme);
        Assert.Equal(0, settings.AccentIndex);
    }
}
