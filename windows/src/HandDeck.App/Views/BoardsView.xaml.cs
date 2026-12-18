using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using HandDeck.App.Localization;
using HandDeck.App.Services;
using HandDeck.Core.Dashboard;
using HandDeck.Server;
using Microsoft.Win32;

namespace HandDeck.App.Views;

public partial class BoardsView : UserControl
{
    private readonly AppHost _host = App.Current.Host;
    private readonly LayoutLibrary _library;
    private List<LayoutFile> _files = [];
    private LayoutFile? _chosen;
    private LayoutFile? _editing;
    private int _tab;
    private string? _deviceId;
    private ComboBox? _devices;
    private bool _busy;
    private TextBlock? _offline;
    private string _lastSync = "";
    private static bool Pl => Loc.Instance.Language == "pl";
    private static string T(string pl, string en) => Pl ? pl : en;

    public BoardsView()
    {
        InitializeComponent();
        _library = new(Path.Combine(_host.DataDir, "profiles"));
        IsVisibleChanged += (_, _) => { if (IsVisible) Render(); };
        _host.ServerStateChanged += () => Ui.Post(() => { if (IsVisible) RefreshDevices(); });
    }

    private void Render()
    {
        Header.Children.Clear();
        Workspace.Children.Clear();
        _devices = null;
        if (_editing != null) Editor();
        else Library();
    }

    private void Try(Action action)
    {
        try { action(); }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException
            or System.Text.Json.JsonException or InvalidOperationException or KeyNotFoundException or FormatException)
        {
            Status.Text = T("Nie udało się wykonać operacji. ", "Operation failed. ") + ex.Message;
        }
    }

    private Brush Ink(string key) => (Brush)FindResource(key + "Brush");

    private TextBlock Label(string value, double size = 14, bool muted = false) => new()
    {
        Text = value, FontSize = size, FontWeight = size >= 16 ? FontWeights.SemiBold : FontWeights.Normal,
        Foreground = Ink(muted ? "SubText" : "Text"), TextWrapping = TextWrapping.Wrap,
        VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4)
    };

    private Button Btn(string caption, Action action, bool active = false)
    {
        var b = new Button { Content = caption, Margin = new Thickness(3), Padding = new Thickness(10,6,10,6),
            Cursor = System.Windows.Input.Cursors.Hand, VerticalAlignment = VerticalAlignment.Center };
        if (active) b.Style = (Style)FindResource("AccentButton");
        b.Click += (_, _) => Try(action);
        return b;
    }

    private Border Card(UIElement child, double padding = 12) => new()
    {
        Style = (Style)FindResource("Card"), Padding = new Thickness(padding),
        Margin = new Thickness(5), Child = child
    };

    private static ScrollViewer Scroll(UIElement content) => new()
    {
        Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
    };

    private static void DockTo(DockPanel parent, UIElement child, Dock side)
    {
        DockPanel.SetDock(child, side);
        parent.Children.Add(child);
    }

    private void Library()
    {
        Try(() => _files = _library.Read(name => Status.Text = T("Pominięto ", "Skipped ") + name).ToList());
        DockTo(Header, Btn(T("＋ Nowy profil", "＋ New profile"), () =>
            Open(new LayoutFile { Profile = new() { Name = T("Nowy profil", "New profile") } }), true), Dock.Right);
        DockTo(Header, Btn(T("Importuj", "Import"), Import), Dock.Right);
        Header.Children.Add(Label(T("Pulpity", "Dashboards"), 29));
        var body = new DockPanel();
        Workspace.Children.Add(body);
        var tabs = new WrapPanel { Margin = new Thickness(0,0,0,10) };
        DockTo(body, tabs, Dock.Top);
        var captions = new[] { T("Moje profile", "My profiles"), T("Szablony", "Templates"), T("Synchronizacja", "Sync") };
        for (int i = 0; i < captions.Length; i++)
        {
            int index = i;
            tabs.Children.Add(Btn(captions[i], () => { _tab = index; _chosen = null; Render(); }, _tab == i));
        }
        var entries = _tab == 1 ? LayoutLibrary.Templates(Pl).ToList() : _files;
        if (_tab != 0)
        {
            _chosen = entries.FirstOrDefault(e => e.Profile.Id == _chosen?.Profile.Id)
                ?? (_tab == 1 ? entries.FirstOrDefault(e => e.Profile.Name == _chosen?.Profile.Name) : null)
                ?? entries.FirstOrDefault();
            var sync = Card(Scroll(SyncPanel()));
            sync.Width = Math.Clamp(ActualWidth * .32, 228, 324);
            DockTo(body, sync, Dock.Right);
        }
        var search = new TextBox { Margin = new Thickness(5), MaxLength = 40, MinWidth = 100 };
        var row = new DockPanel();
        DockTo(row, Label(T("Szukaj", "Search"), 13, true), Dock.Left);
        if (_tab == 0 && entries.Count == 0)
            DockTo(row, Label(T("Zacznij od szablonu", "Start with a template"), 14, true), Dock.Right);
        row.Children.Add(search);
        DockTo(body, row, Dock.Top);
        var cards = new UniformGrid { VerticalAlignment = VerticalAlignment.Top };
        var scroller = Scroll(cards);
        scroller.SizeChanged += (_, _) => cards.Columns = Math.Clamp((int)(scroller.ActualWidth / 248), 1, 4);
        body.Children.Add(scroller);
        void Filter()
        {
            cards.Children.Clear();
            if (_tab == 0 && entries.Count == 0)
            {
                foreach (var example in LayoutLibrary.Templates(Pl))
                {
                    if (!example.Profile.Name.Contains(search.Text.Trim(), StringComparison.CurrentCultureIgnoreCase)) continue;
                    cards.Children.Add(ProfileCard(example, true));
                }
            }
            foreach (var file in entries.Where(f => f.Profile.Name.Contains(search.Text.Trim(), StringComparison.CurrentCultureIgnoreCase)))
                cards.Children.Add(ProfileCard(file));
            if (cards.Children.Count == 0)
            {
                var empty = new StackPanel();
                empty.Children.Add(Label(T("Brak profili", "No profiles"), 17));
                empty.Children.Add(Btn(T("Przeglądaj szablony", "Browse templates"), () => { _tab = 1; Render(); }, true));
                cards.Children.Add(Card(empty));
            }
        }
        search.TextChanged += (_, _) => Filter();
        Filter();
    }

    private Border ProfileCard(LayoutFile file, bool example = false)
    {
        var panel = new StackPanel();
        var preview = new Viewbox { Height = 145, Stretch = Stretch.Uniform, Child = Thumbnail(file) };
        var pick = new Button { Content = preview, HorizontalContentAlignment = HorizontalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Stretch, Background = Ink("Bg"), Padding = new Thickness(3), BorderThickness = new Thickness(0) };
        pick.Click += (_, _) =>
        {
            if (_tab == 0) Open(LayoutFile.Decode(file.Encode()));
            else { _chosen = file; Render(); }
        };
        panel.Children.Add(pick);
        var footer = new DockPanel();
        if (_tab == 0 && !example)
        {
            var menu = new ContextMenu();
            void Item(string text, Action run)
            {
                var item = new MenuItem { Header = text };
                item.Click += (_, _) => Try(run);
                menu.Items.Add(item);
            }
            Item(T("Synchronizuj", "Sync"), () => { _chosen = file; _tab = 2; Render(); });
            Item(T("Duplikuj", "Duplicate"), () => Open(file.Copy()));
            Item(T("Eksportuj JSON", "Export JSON"), () => Export(file));
            Item(T("Usuń", "Delete"), () =>
            {
                if (MessageBox.Show(T("Usunąć lokalny profil ", "Delete local profile ") + file.Profile.Name + "?",
                    "HandDeck", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
                _library.Remove(file);
                Render();
            });
            var more = Btn("•••", () => menu.IsOpen = true);
            menu.PlacementTarget = more;
            DockTo(footer, more, Dock.Right);
        }
        var edit = Btn(_tab == 1 || example ? T("Użyj", "Use") : T("Edytuj", "Edit"),
            () => Open(_tab == 1 || example ? file.Copy() : LayoutFile.Decode(file.Encode())));
        edit.Padding = new Thickness(7,4,7,4);
        DockTo(footer, edit, Dock.Right);
        var name = Label(file.Profile.Name, 15);
        name.FontWeight = FontWeights.SemiBold;
        name.TextTrimming = TextTrimming.CharacterEllipsis;
        name.TextWrapping = TextWrapping.NoWrap;
        name.ToolTip = file.Profile.Name;
        footer.Children.Add(name);
        panel.Children.Add(footer);
        var card = Card(panel, 7);
        if (_tab != 0 && file == _chosen) card.BorderBrush = Ink("Accent");
        return card;
    }

    private void Import()
    {
        var picker = new OpenFileDialog { Filter = "JSON|*.json" };
        if (picker.ShowDialog() != true) return;
        if (new FileInfo(picker.FileName).Length > LayoutLibrary.Limit) throw new InvalidDataException("JSON > 1 MB");
        var files = LayoutLibrary.Import(File.ReadAllText(picker.FileName));
        foreach (var file in files) _library.Save(file);
        Status.Text = T("Zaimportowano profile: ", "Imported profiles: ") + files.Count;
        _tab = 0;
        Render();
    }

    private static void Export(LayoutFile file)
    {
        var picker = new SaveFileDialog { Filter = "JSON|*.json", FileName = "HandDeck-" + file.Profile.Id + ".json" };
        if (picker.ShowDialog() == true) File.WriteAllText(picker.FileName, file.Encode());
    }

    private void RefreshDevices()
    {
        if (_devices == null) return;
        var devices = _host.Server?.Clients.GroupBy(c => c.DeviceId).Select(g => g.First()).ToList() ?? [];
        if (_offline != null) _offline.Visibility = devices.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        if (_devices.Items.OfType<ClientView>().Select(c => c.DeviceId).SequenceEqual(devices.Select(c => c.DeviceId))) return;
        var wanted = _deviceId;
        _devices.ItemsSource = devices;
        _devices.SelectedItem = devices.FirstOrDefault(d => d.DeviceId == wanted) ?? (wanted == null ? devices.FirstOrDefault() : null);
    }

    private StackPanel SyncPanel()
    {
        var panel = new StackPanel();
        panel.Children.Add(Label(T("Synchronizacja", "Sync"), 20));
        var symbol = Label("\uE7F4   \uE895   \uE8EA", 30);
        symbol.FontFamily = new FontFamily("Segoe MDL2 Assets");
        symbol.Foreground = Ink("Accent");
        symbol.HorizontalAlignment = HorizontalAlignment.Center;
        symbol.Margin = new Thickness(0,24,0,24);
        panel.Children.Add(symbol);
        panel.Children.Add(Label(T("Połączone urządzenie", "Connected device"), 13, true));
        _devices = new ComboBox { DisplayMemberPath = "DeviceName", Margin = new Thickness(4) };
        _devices.SelectionChanged += (sender, _) => _deviceId = ((sender as ComboBox)?.SelectedItem as ClientView)?.DeviceId;
        panel.Children.Add(_devices);
        _offline = Label(T("Brak połączenia. Otwórz HandDeck 0.8.0 na telefonie.", "Offline. Open HandDeck 0.8.0 on your phone."), 13, true);
        panel.Children.Add(_offline);
        RefreshDevices();
        panel.Children.Add(Label(T("Wybrany profil", "Selected profile"), 13, true));
        panel.Children.Add(Label(_chosen?.Profile.Name ?? "—", 17));
        var add = new RadioButton { IsChecked = true, Content = T("Utwórz nowy profil", "Create a copy"), Margin = new Thickness(4,12,4,6) };
        var replace = new RadioButton { Content = T("Zastąp aktywny", "Replace active"), Margin = new Thickness(4,4,4,16) };
        panel.Children.Add(add);
        panel.Children.Add(replace);
        var send = Btn(T("Wyślij na telefon", "Send to phone"), () => _ = Transfer(replace.IsChecked == true ? "replace" : "add"), true);
        send.IsEnabled = _chosen != null;
        panel.Children.Add(send);
        panel.Children.Add(Btn(T("Pobierz z telefonu", "Get from phone"), () => _ = Transfer("pull")));
        panel.Children.Add(Label(T("Potwierdź na telefonie. Pobieranie tworzy lokalną kopię aktywnego profilu.", "Confirm on your phone. Downloads create a local copy of its active profile."), 13, true));
        panel.Children.Add(Label(_lastSync, 13));
        return panel;
    }

    private async Task Transfer(string action)
    {
        if (_busy) return;
        if (_host.Server is not { IsRunning: true } server || _devices?.SelectedItem is not ClientView client)
        {
            Status.Text = T("Połącz i wybierz urządzenie z HandDeck 0.8.0.", "Connect and select a device with HandDeck 0.8.0.");
            return;
        }
        _busy = true;
        try
        {
            var file = action == "pull" ? null : _chosen?.Copy();
            Status.Text = T("Potwierdź na urządzeniu ", "Confirm on ") + client.DeviceName + " (120 s)";
            var result = await server.Layouts.StartAsync(client.DeviceId, action, file);
            if (result.Status != "ok")
            {
                Status.Text = result.Status == "declined" ? T("Odrzucono", "Declined") : T("Błąd profilu na urządzeniu", "Device profile error");
                return;
            }
            if (result.File != null)
            {
                var copy = result.File.Copy();
                _library.Save(copy);
                if (_editing == null) { _tab = 0; _chosen = copy; }
            }
            _lastSync = $"{DateTime.Now:t}  ·  {client.DeviceName}  ·  {(file ?? result.File)!.Profile.Name}";
            Status.Text = T("Zsynchronizowano ", "Synced ") + _lastSync;
            if (_editing == null) Render();
        }
        catch (Exception ex) when (ex is TimeoutException or OperationCanceledException or InvalidOperationException or IOException or InvalidDataException or UnauthorizedAccessException)
        {
            Status.Text = T("Brak potwierdzenia. Sprawdź połączenie, wersję aplikacji i profil.", "No confirmation. Check the connection, app version and profile.");
        }
        finally { _busy = false; }
    }
}
