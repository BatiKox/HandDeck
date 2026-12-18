using System.Text;
using System.Text.Json;
using HandDeck.Core.Protocol;

namespace HandDeck.Core.Dashboard;

public sealed class LayoutLibrary(string directory)
{
    public const int Limit = 1_000_000;
    private static string Key(LayoutFile file)
    {
        var id = file.Profile.Id;
        if (id.Length != 16 || !id.All(char.IsAsciiHexDigit)) throw new InvalidDataException();
        return id + ".json";
    }

    public IEnumerable<LayoutFile> Read(Action<string> invalid)
    {
        Directory.CreateDirectory(directory);
        foreach (var path in Directory.EnumerateFiles(directory, "*.json").OrderByDescending(File.GetLastWriteTimeUtc))
        {
            LayoutFile file;
            try
            {
                if (new FileInfo(path).Length > Limit) throw new InvalidDataException();
                file = LayoutFile.Decode(File.ReadAllText(path));
                if (Key(file) != Path.GetFileName(path)) throw new InvalidDataException();
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or JsonException or UnauthorizedAccessException)
            {
                invalid(Path.GetFileName(path));
                continue;
            }
            yield return file;
        }
    }

    public void Save(LayoutFile file)
    {
        if (!file.Valid()) throw new InvalidDataException("Invalid dashboard");
        var data = Encoding.UTF8.GetBytes(file.Encode());
        if (data.Length > Limit) throw new InvalidDataException("Profile > 1 MB");
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, Key(file));
        File.WriteAllBytes(path + ".tmp", data);
        File.Move(path + ".tmp", path, true);
    }

    public void Remove(LayoutFile file) => File.Delete(Path.Combine(directory, Key(file)));

    // Accept both a single transfer and the original full Android export. Only read layout fields.
    public static List<LayoutFile> Import(string json)
    {
        if (Encoding.UTF8.GetByteCount(json) > Limit) throw new InvalidDataException();
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (!root.TryGetProperty("profiles", out var profiles)) return [LayoutFile.Decode(json).Copy()];
        if (root.GetProperty("version").GetInt32() != 1 || profiles.GetArrayLength() is < 1 or > 12)
            throw new InvalidDataException();
        bool fine = root.TryGetProperty("theme", out var theme) && theme.TryGetProperty("grid", out var grid)
            && grid.GetString() == "fine";
        return profiles.EnumerateArray().Select(p => new LayoutFile
        {
            Fine = fine,
            Profile = p.Deserialize<BoardProfile>(Json.Options) ?? throw new InvalidDataException()
        }.Copy()).ToList();
    }

    public static IEnumerable<LayoutFile> Templates(bool pl)
    {
        yield return Build("Gaming", "chart:cpu chart:gpu ram macros mixer media");
        yield return Build("Dashboard", "clock_digital weather media cpu gpu ram macros volume");
        yield return Build(pl ? "Muzyka" : "Music", "media volume mixer audio_devices");
        yield return Build(pl ? "Praca" : "Work", "calendar timer focus macros connection");
        yield return Build("Monitoring", "chart:cpu chart:gpu chart:ram chart:net_down disks battery");
        yield return Build(pl ? "Nocny" : "Night", "clock_digital date weather alarm");
    }

    private static LayoutFile Build(string name, string content)
    {
        var file = new LayoutFile { Profile = new() { Name = name } };
        foreach (bool wide in new[] { false, true })
        {
            var page = (wide ? file.Profile.Landscape : file.Profile.Portrait).Pages[0];
            page.Name = name == "Gaming" ? "Gaming" : "";
            foreach (var token in content.Split(' '))
            {
                var parts = token.Split(':');
                var spec = LayoutFile.Catalog.Single(c => c.Type == parts[0]);
                var tile = new Tile { Type = spec.Type, W = spec.W, H = spec.H };
                if (spec.Type == "chart")
                {
                    tile.Options["metric"] = parts[1];
                    tile.Options["color"] = parts[1] switch
                    {
                        "gpu" => "#BB79FF", "ram" => "#5CA4FF", "net_down" => "#FFAB4B", _ => "#20DFCE"
                    };
                    if (!wide) tile.W = 2;
                }
                if (!wide && spec.Type is "cpu" or "gpu") tile.W = 2;
                if (name == "Gaming")
                {
                    tile.W = wide ? spec.Type switch { "ram" or "mixer" => 2, _ => 3 } : tile.W;
                    tile.H = spec.Type switch { "chart" or "ram" => 2, "macros" when !wide => 2, _ => 3 };
                    if (spec.Type == "ram") tile.Options["show_uptime"] = "false";
                }
                if (!file.Place(page, wide, tile)) throw new InvalidOperationException();
            }
        }
        return file;
    }
}
