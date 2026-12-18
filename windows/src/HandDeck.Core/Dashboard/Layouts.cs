using System.Text.Json;
using HandDeck.Core.Protocol;

namespace HandDeck.Core.Dashboard;

public sealed class Tile
{
    public string Id { get; set; } = LayoutFile.NewId();
    public string Type { get; set; } = "";
    public int Col { get; set; }
    public int Row { get; set; }
    public int W { get; set; }
    public int H { get; set; }
    public Dictionary<string, string> Options { get; set; } = [];
}

public sealed class BoardPage
{
    public string Id { get; set; } = LayoutFile.NewId();
    public string Name { get; set; } = "";
    public List<Tile> Widgets { get; set; } = [];
}

public sealed class BoardLayout
{
    public List<BoardPage> Pages { get; set; } = [new()];
}

public sealed class BoardProfile
{
    public string Id { get; set; } = LayoutFile.NewId();
    public string Name { get; set; } = "";
    public BoardLayout Portrait { get; set; } = new();
    public BoardLayout Landscape { get; set; } = new();
}

public sealed record WidgetSpec(string Type, int W, int H, int MinW = 2, int MinH = 2);

public sealed class LayoutFile
{
    public int Version { get; set; } = 1;
    public bool Fine { get; set; }
    public BoardProfile Profile { get; set; } = new();
    public static string NewId() => Guid.NewGuid().ToString("N")[..16];

    // Keep in sync with Android WidgetTypes and GridEngine.
    public static readonly WidgetSpec[] Catalog =
    [
        new("cpu",4,3), new("gpu",4,3), new("ram",4,2), new("disks",4,4),
        new("network",4,3), new("battery",4,2), new("chart",4,3), new("connection",4,2),
        new("media",4,4,3,3), new("volume",4,2), new("mixer",4,4), new("audio_devices",4,4,2,3),
        new("macros",4,3), new("focus",4,2), new("clock_digital",4,2,2,1), new("clock_analog",3,3),
        new("date",4,1,2,1), new("calendar",4,4,3,3), new("alarm",4,3,3), new("stopwatch",4,3,3),
        new("timer",4,3,3), new("weather",4,2)
    ];

    public int Columns(bool landscape) => (landscape ? 8 : 4) * (Fine ? 2 : 1);

    public bool Fits(BoardPage page, bool landscape, Tile tile, int x, int y, int width, int height)
    {
        int f = Fine ? 2 : 1;
        var spec = Catalog.FirstOrDefault(c => c.Type == tile.Type);
        return spec != null && x >= 0 && y is >= 0 and <= 60 &&
            width >= f * spec.MinW && width <= 8 * f && x <= Columns(landscape) - width &&
            height >= f * spec.MinH && height <= (tile.Type == "media" ? 10 : 8) * f &&
            !page.Widgets.Any(b => b != tile && x < b.Col + b.W && b.Col < x + width &&
                y < b.Row + b.H && b.Row < y + height);
    }

    public bool Place(BoardPage page, bool landscape, Tile tile, int? col = null, int? row = null)
    {
        if (page.Widgets.Count >= 60) return false;
        for (int y = row ?? 0; y <= (row ?? 60); y++)
        for (int x = col ?? 0; x <= (col ?? Columns(landscape) - tile.W); x++)
        {
            if (!Fits(page, landscape, tile, x, y, tile.W, tile.H)) continue;
            tile.Col = x;
            tile.Row = y;
            page.Widgets.Add(tile);
            return true;
        }
        return false;
    }

    public bool Valid()
    {
        var ids = new HashSet<string>();
        bool Unique(string? id) => !string.IsNullOrWhiteSpace(id) && id.Length <= 64 && ids.Add(id);
        if (Version != 1 || Profile == null || !Unique(Profile.Id) || string.IsNullOrWhiteSpace(Profile.Name)
            || Profile.Name.Length > 40) return false;
        foreach (bool wide in new[] { false, true })
        {
            var layout = wide ? Profile.Landscape : Profile.Portrait;
            if (layout?.Pages is not { Count: >= 1 and <= 8 }) return false;
            foreach (var p in layout.Pages)
            {
                if (p == null || !Unique(p.Id) || p.Name is not { Length: <= 40 } ||
                    p.Widgets is not { Count: <= 60 } || p.Widgets.Any(t => t == null)) return false;
                foreach (var t in p.Widgets)
                    if (t.Type == "chart" && t.Options?.GetValueOrDefault("metric") is not
                            ("cpu" or "gpu" or "ram" or "net_down" or "net_up" or "cpu_temp" or "gpu_temp") ||
                        !Unique(t.Id) || t.Options is not { Count: <= 20 } ||
                        t.Options.Any(k => k.Key.Length > 30 || k.Value is not { Length: <= 200 }) ||
                        !Fits(p, wide, t, t.Col, t.Row, t.W, t.H)) return false;
            }
        }
        return true;
    }

    public string Encode() => JsonSerializer.Serialize(this, Json.Options);
    public static LayoutFile Decode(string text)
    {
        var file = JsonSerializer.Deserialize<LayoutFile>(text, Json.Options);
        return file?.Valid() == true ? file : throw new InvalidDataException("Invalid dashboard");
    }

    public LayoutFile Copy()
    {
        var copy = Decode(Encode());
        copy.Profile.Id = NewId();
        foreach (var p in copy.Profile.Portrait.Pages.Concat(copy.Profile.Landscape.Pages))
        {
            p.Id = NewId();
            foreach (var t in p.Widgets) t.Id = NewId();
        }
        return copy;
    }
}
