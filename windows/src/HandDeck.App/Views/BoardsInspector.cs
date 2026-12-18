using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using HandDeck.Core.Dashboard;

namespace HandDeck.App.Views;

public partial class BoardsView
{
    private void Inspect()
    {
        var items = _properties.Children;
        items.Clear();
        items.Add(Label(T("Właściwości", "Properties"), 18));
        if (Selection is null)
        {
            var fine = new CheckBox { Content = T("Gęsta siatka", "Fine grid"), IsChecked = FileModel.Fine, Margin = new Thickness(4) };
            fine.Click += (_, _) =>
            {
                // Keep IDs stable. Never round a fine layout if cells do not line up exactly.
                var next = LayoutFile.Decode(FileModel.Encode());
                next.Fine = !FileModel.Fine;
                var tiles = next.Profile.Portrait.Pages.Concat(next.Profile.Landscape.Pages).SelectMany(p => p.Widgets);
                foreach (var t in tiles)
                {
                    if (!next.Fine && ((t.Col | t.Row | t.W | t.H) & 1) != 0) { Blocked(); Inspect(); return; }
                    t.Col = next.Fine ? t.Col * 2 : t.Col / 2;
                    t.Row = next.Fine ? t.Row * 2 : t.Row / 2;
                    t.W = next.Fine ? t.W * 2 : t.W / 2;
                    t.H = next.Fine ? t.H * 2 : t.H / 2;
                }
                if (!next.Valid()) { Blocked(); Inspect(); return; }
                Change(() => _editing = next, true);
            };
            items.Add(fine);
        }
        items.Add(Label(T("Nazwa strony", "Page name"), 13, true));
        var name = new TextBox { Text = Page.Name, MaxLength = 40, Margin = new Thickness(3) };
        var current = Page;
        name.LostKeyboardFocus += (_, _) =>
        {
            if (_editing != null && current == Page && name.Text.Trim() != current.Name)
                Change(() => current.Name = name.Text.Trim(), true);
        };
        items.Add(name);
        if (Pages.Count > 1)
            items.Add(Btn(T("Usuń stronę", "Delete page"), () => Change(() =>
            {
                Pages.RemoveAt(_page);
                _page = 0;
                _selected = null;
            }, true)));
        if (Selection is not { } tile)
        {
            items.Add(Label(T("Kliknij widget lub przeciągnij go na siatkę. Zaznacz kafelek i przeciągnij jego prawy dolny róg, aby zmienić rozmiar.",
                "Click a widget or drag it to the grid. Select a tile and drag its bottom right corner to resize."), 13, true));
            return;
        }

        items.Add(Label(Title(tile.Type), 17));
        var coords = new UniformGrid { Columns = 2 };
        var fields = new List<TextBox>();
        foreach (var (label, number) in new[] { ("X",tile.Col), ("Y",tile.Row), ("W",tile.W), ("H",tile.H) })
        {
            var field = new TextBox { Text = number.ToString(), MaxLength = 2, Margin = new Thickness(2) };
            fields.Add(field);
            var pair = new DockPanel();
            DockTo(pair, Label(label,12,true), Dock.Left);
            pair.Children.Add(field);
            coords.Children.Add(pair);
        }
        items.Add(coords);
        items.Add(Btn(T("Zastosuj pozycję", "Apply bounds"), () =>
        {
            var values = fields.Select(f => int.TryParse(f.Text, out var value) ? value : -1).ToArray();
            Move(tile, values[0], values[1], values[2], values[3]);
        }));
        if (tile.Type == "chart")
        {
            string[] metrics = ["cpu","gpu","ram","net_down","net_up","cpu_temp","gpu_temp"];
            var metric = new ComboBox { ItemsSource = metrics, SelectedItem = tile.Options.GetValueOrDefault("metric","cpu"), Margin = new Thickness(4) };
            metric.SelectionChanged += (_, _) =>
            {
                if (metric.SelectedItem is string key) SetOption(tile, "metric", key);
            };
            items.Add(metric);
            items.Add(Label(T("Kolor wykresu", "Chart color"), 13, true));
            var colors = new WrapPanel();
            foreach (string value in new[] { "#20DFCE", "#BB79FF", "#F15DAB", "#5CA4FF", "#FFAB4B" })
            {
                var button = Btn("", () => SetOption(tile, "color", value));
                button.Padding = new Thickness(0);
                button.Width = 26;
                button.Height = 26;
                button.Background = (Brush)new BrushConverter().ConvertFromString(value)!;
                button.ToolTip = value;
                colors.Children.Add(button);
            }
            items.Add(colors);
        }
        string[] fieldsForType = tile.Type switch
        {
            "cpu" => ["name","usage","bar","temp","clock","power","cores"],
            "gpu" => ["name","usage","bar","temp","clock","power","vram","fan"],
            "ram" => ["usage","bar","detail","uptime"], "network" => ["name","down","up"],
            "media" => ["art","artist","album","seek","source"], "volume" => ["device"],
            "focus" => ["process","mute"], "disks" => ["usage","free","temp"],
            "battery" => ["level","status","time"], "connection" => ["host","latency","transport"],
            "clock_digital" => ["seconds","h24"], _ => []
        };
        foreach (var field in fieldsForType)
        {
            var key = tile.Type == "clock_digital" ? field : "show_" + field;
            var caption = field switch
            {
                "name" => T("Nazwa","Name"), "usage" => T("Użycie","Usage"), "bar" => T("Pasek","Bar"),
                "temp" => T("Temperatura","Temperature"), "clock" => T("Taktowanie","Clock"), "power" => T("Moc","Power"),
                "cores" => T("Rdzenie","Cores"), "fan" => T("Wentylator","Fan"), "detail" => T("Szczegóły","Details"),
                "uptime" => T("Czas pracy","Uptime"), "down" => T("Pobieranie","Download"), "up" => T("Wysyłanie","Upload"),
                "art" => T("Okładka","Artwork"), "artist" => T("Wykonawca","Artist"), "seek" => T("Przewijanie","Seek"),
                "source" => T("Źródło","Source"), "device" => T("Urządzenie","Device"), "process" => T("Proces","Process"),
                "mute" => T("Wyciszenie","Mute"), "free" => T("Wolne","Free"), "level" => T("Poziom","Level"),
                "time" => T("Czas","Time"), "latency" => T("Opóźnienie","Latency"), "seconds" => T("Sekundy","Seconds"),
                "h24" => "24 h", _ => field
            };
            var box = new CheckBox { Content = caption, Margin = new Thickness(4,2,4,2),
                IsChecked = tile.Options.GetValueOrDefault(key, field == "seconds" ? "false" : "true") == "true" };
            box.Click += (_, _) => SetOption(tile, key, box.IsChecked == true ? "true" : "false");
            items.Add(box);
        }
        items.Add(Btn(T("Duplikuj", "Duplicate"), () => Insert(new Tile
            { Type = tile.Type, W = tile.W, H = tile.H, Options = new(tile.Options) })));
        items.Add(Btn(T("Usuń widget", "Remove widget"), () => Change(() =>
        {
            Page.Widgets.Remove(tile);
            _selected = null;
        })));
    }

    private void SetOption(Tile tile, string key, string value)
    {
        if (tile.Options.Count >= 20 && !tile.Options.ContainsKey(key)) { Blocked(); Inspect(); return; }
        Change(() => tile.Options[key] = value);
    }
}
