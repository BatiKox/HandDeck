using HandDeck.Core.Dashboard;

namespace HandDeck.Tests;

public class LayoutTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TemplatesRoundTripAndCopiesHaveNewIds(bool pl)
    {
        foreach (var file in LayoutLibrary.Templates(pl))
        {
            Assert.True(file.Valid());
            Assert.Equal(file.Encode(), LayoutFile.Decode(file.Encode()).Encode());
            var clone = Assert.Single(LayoutLibrary.Import(file.Encode()));
            Assert.True(clone.Valid());
            Assert.NotEqual(file.Profile.Id, clone.Profile.Id);
            Assert.NotEqual(file.Profile.Landscape.Pages[0].Widgets[0].Id, clone.Profile.Landscape.Pages[0].Widgets[0].Id);
        }
    }

    [Fact]
    public void BoundsCollisionsAndFineGrid()
    {
        var file = new LayoutFile { Profile = new() { Name = "A" } };
        var page = file.Profile.Portrait.Pages[0];
        Assert.True(file.Place(page, false, new Tile { Type = "cpu", W = 2, H = 3 }));
        Assert.False(file.Place(page, false, new Tile { Type = "gpu", W = 2, H = 3 }, 1, 0));
        Assert.False(file.Place(page, false, new Tile { Type = "bad", W = 2, H = 3 }));
        Assert.False(file.Place(page, false, new Tile { Type = "gpu", W = 3, H = 2 }, 2, 0));
        file.Fine = true;
        Assert.False(file.Valid());
        Assert.True(file.Place(page, false, new Tile { Type = "cpu", W = 4, H = 4 }, 4, 0));
    }

    [Fact]
    public void LegacyImportDiscardsPrivateSettings()
    {
        var file = LayoutLibrary.Templates(true).First();
        var input = System.Text.Json.JsonSerializer.Serialize(new { version = 1, weather = new { name = "PRIVATE" },
            theme = new { grid = "normal" }, profiles = new[] { file.Profile } }, HandDeck.Core.Protocol.Json.Options);
        var copy = Assert.Single(LayoutLibrary.Import(input));
        Assert.DoesNotContain("PRIVATE", copy.Encode());
        Assert.Equal("Gaming", copy.Profile.Name);
    }
}
