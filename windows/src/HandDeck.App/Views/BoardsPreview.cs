using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using HandDeck.Core.Dashboard;

namespace HandDeck.App.Views;

public partial class BoardsView
{
    private static string Title(string type) => type switch
    {
        "cpu" => T("Procesor","CPU"), "gpu" => "GPU", "ram" => "RAM", "disks" => T("Dyski","Disks"),
        "network" => T("Sieć","Network"), "battery" => T("Bateria","Battery"), "chart" => T("Wykres","Chart"),
        "media" => T("Odtwarzacz","Media player"), "volume" => T("Głośność","Volume"), "mixer" => T("Mikser","Mixer"),
        "connection" => T("Połączenie","Connection"), "audio_devices" => T("Urządzenia audio","Audio devices"),
        "macros" => T("Makra","Macros"), "focus" => T("Aktywne okno","Active window"),
        "clock_digital" => T("Zegar cyfrowy","Digital clock"), "clock_analog" => T("Zegar analogowy","Analog clock"),
        "calendar" => T("Kalendarz","Calendar"), "alarm" => T("Budzik","Alarm"), "stopwatch" => T("Stoper","Stopwatch"),
        "timer" => T("Minutnik","Timer"), "weather" => T("Pogoda","Weather"), "date" => T("Data","Date"),
        _ => type
    };

    private Canvas Thumbnail(LayoutFile file)
    {
        int f = file.Fine ? 2 : 1;
        var page = file.Profile.Landscape.Pages[0];
        bool wide = page.Widgets.Count != 0;
        if (!wide) page = file.Profile.Portrait.Pages[0];
        double cell = 56.0 / f;
        var surface = new Canvas { Width = 448, Height = 300, ClipToBounds = true, Background = Ink("Bg") };
        if (page.Widgets.Count == 0) surface.Children.Add(Label(T("Pusty układ", "Empty layout"), 22, true));
        foreach (var t in page.Widgets.Where(t => t.Row * cell < 300))
            surface.Children.Add(TilePreview(t,cell));
        return surface;
    }

    private Border TilePreview(Tile t, double cell)
    {
        double width = Math.Max(12, t.W * cell - 6), height = Math.Max(12, t.H * cell - 6);
        var layer = new Grid { ClipToBounds = true };
        var border = Card(layer, 0);
        border.Margin = new Thickness(0);
        border.Width = width;
        border.Height = height;
        border.CornerRadius = new CornerRadius(10);
        Canvas.SetLeft(border, t.Col * cell + 3);
        Canvas.SetTop(border, t.Row * cell + 3);
        string metric = t.Type == "chart" ? t.Options.GetValueOrDefault("metric", "cpu") : t.Type;
        if (metric.Length == 0) metric = "cpu";
        var color = metric switch
        {
            "gpu" => "#BC7DFF", "ram" => "#589AFF", "network" => "#FFB750", _ => "#20CFB9"
        };
        if (t.Type == "chart" && t.Options.TryGetValue("color", out var custom) &&
            custom.Length == 7 && custom.StartsWith('#') && custom.Skip(1).All(char.IsAsciiHexDigit)) color = custom;
        var ink = (Color)ColorConverter.ConvertFromString(color);
        var panel = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        layer.Children.Add(new Viewbox { Child = panel, Margin = new Thickness(5), StretchDirection = t.Type == "chart" ? StretchDirection.Both : StretchDirection.DownOnly });
        void Line(string text, int size)
        {
            var line = Label(text, size);
            line.TextWrapping = TextWrapping.NoWrap;
            line.HorizontalAlignment = HorizontalAlignment.Center;
            panel.Children.Add(line);
        }
        bool show(string field) => t.Options.GetValueOrDefault(field) != "false";
        if (t.Type is "cpu" or "gpu" or "ram" or "chart" or "network")
        {
            var head = new StackPanel { Orientation = Orientation.Horizontal };
            head.Children.Add(Label(metric.ToUpperInvariant(), 16));
            if (show("show_usage")) head.Children.Add(Label(metric switch
            {
                "ram" => "72%", "gpu" => "78%", "network" or "net_up" or "net_down" => "12 MB/s",
                "cpu_temp" or "gpu_temp" => "56 °C", _ => "62%"
            }, 17));
            panel.Children.Add(head);
            if (t.Type == "chart")
            {
                var rng = new Random(metric.Length + metric[0]);
                panel.Children.Add(new Sparkline { Width = 125, Height = 52, Color = ink,
                    Samples = Enumerable.Range(0,32).Select(i => 45 + Math.Sin(i * .49) * 22 + rng.Next(-16,17)).ToArray() });
            }
            else
            {
                if (show("show_name") && t.Type is "cpu" or "gpu") Line(t.Type == "cpu" ? "Ryzen 7" : "Radeon RX", 13);
                if (show("show_bar")) panel.Children.Add(new ProgressBar { Value = 68, Width = 112, Height = 6, Foreground = new SolidColorBrush(ink) });
                if (show("show_temp") && t.Type is "cpu" or "gpu") Line("56 °C", 13);
            }
        }
        else if (t.Type == "macros")
        {
            var keys = new UniformGrid { Columns = 3 };
            string[] colors = ["#245EB8","#6551BD","#157D5D","#BF4769","#A04F11","#305171"];
            int n = 0;
            foreach (var glyph in new[] { "▶", "♫", "✦", "◉", "★", "⌂" })
            {
                var label = Label(glyph, 18);
                label.Foreground = Brushes.White;
                label.HorizontalAlignment = HorizontalAlignment.Center;
                keys.Children.Add(new Border { Background = (Brush)new BrushConverter().ConvertFromString(colors[n++])!,
                    Margin = new Thickness(3), CornerRadius = new CornerRadius(7), Width = 42, Child = label });
            }
            panel.Children.Add(keys);
        }
        else if (t.Type is "mixer" or "volume")
        {
            Line(Title(t.Type), 15);
            foreach (int value in t.Type == "mixer" ? new[] { 70, 40, 84 } : new[] { 80 })
                panel.Children.Add(new ProgressBar { Value = value, Width = 140, Height = 7, Margin = new Thickness(5), Foreground = Ink("Accent") });
        }
        else if (t.Type == "media")
        {
            var art = new Border { CornerRadius = new CornerRadius(8), Width = 45, Height = 45,
                Background = new LinearGradientBrush(Colors.DeepPink, Colors.MidnightBlue, 65) };
            if (show("show_art")) panel.Children.Add(art);
            Line("After Dark", 17);
            Line("◀     Ⅱ     ▶", 18);
        }
        else if (t.Type == "weather") Line("☀   18 °C", 24);
        else if (t.Type == "clock_digital") Line(t.Options.GetValueOrDefault("seconds") == "true" ? "18:45:20" : "18:45", 32);
        else
        {
            Line(Title(t.Type), 15);
            Line(t.Type switch
            {
                "timer" => "25:00", "stopwatch" => "00:00", "alarm" => "07:00", "battery" => "84%",
                "calendar" or "date" => DateTime.Today.ToString("d"), "disks" => "C:   120 GB", "focus" => "HandDeck",
                "clock_analog" => "◷", "audio_devices" => "USB Audio", _ => "Wi-Fi   •   12 ms"
            }, 20);
        }
        return border;
    }
}
