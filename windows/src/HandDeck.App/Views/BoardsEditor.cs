using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using HandDeck.Core.Dashboard;

namespace HandDeck.App.Views;

public partial class BoardsView
{
    private bool _wide, _preview;
    private int _page;
    private string? _selected;
    private string _saved = "";
    private readonly List<(string Json, bool Wide, int Page)> _undo = [], _redo = [];
    private Grid _stage = new();
    private StackPanel _properties = new();
    private ScrollViewer _screen = new();
    private Canvas _canvas = new();
    private double _cell;
    private LayoutFile FileModel => _editing!;
    private List<BoardPage> Pages => (_wide ? FileModel.Profile.Landscape : FileModel.Profile.Portrait).Pages;
    private BoardPage Page => Pages[_page];
    private Tile? Selection => Page.Widgets.Find(t => t.Id == _selected);

    private void Open(LayoutFile file)
    {
        _editing = file;
        _saved = _files.Any(f => f.Profile.Id == file.Profile.Id) ? file.Encode() : "";
        _wide = _preview = false;
        _page = 0;
        _selected = null;
        _undo.Clear();
        _redo.Clear();
        Status.Text = "";
        Render();
    }

    private void Back()
    {
        if (_saved != FileModel.Encode())
        {
            var answer = MessageBox.Show(T("Zapisać zmiany przed powrotem?", "Save before going back?"),
                "HandDeck", MessageBoxButton.YesNoCancel);
            if (answer == MessageBoxResult.Cancel) return;
            if (answer == MessageBoxResult.Yes) Save();
        }
        _editing = null;
        _tab = 0;
        Render();
    }

    private void Save()
    {
        _library.Save(FileModel);
        _saved = FileModel.Encode();
        Status.Text = T("Zapisano lokalnie. Aby wysłać profil, wybierz Synchronizacja.", "Saved locally. Open Sync to send the profile.");
    }

    private void Change(Action mutate, bool rebuild = false)
    {
        var before = FileModel.Encode();
        var beforePage = _page;
        mutate();
        if (before == FileModel.Encode()) return;
        _undo.Add((before, _wide, beforePage));
        if (_undo.Count > 40) _undo.RemoveAt(0);
        _redo.Clear();
        Status.Text = T("Niezapisane zmiany", "Unsaved changes");
        if (rebuild) Render();
        else { Draw(); Inspect(); }
    }

    private void History(bool redo)
    {
        var source = redo ? _redo : _undo;
        if (source.Count == 0) return;
        var previous = source[^1];
        source.RemoveAt(source.Count - 1);
        (redo ? _undo : _redo).Add((FileModel.Encode(), _wide, _page));
        _editing = LayoutFile.Decode(previous.Json);
        _wide = previous.Wide;
        _page = Math.Min(previous.Page, Pages.Count - 1);
        _selected = null;
        Status.Text = previous.Json == _saved ? "" : T("Niezapisane zmiany", "Unsaved changes");
        Render();
    }

    private void ChangePage(bool wide, int index)
    {
        _wide = wide;
        _page = index;
        _selected = null;
        Render();
    }

    private void Editor()
    {
        var bar = new WrapPanel();
        Header.Children.Add(bar);
        bar.Children.Add(Btn("←", Back));
        var name = new TextBox { Text = FileModel.Profile.Name, Width = 152, MaxLength = 40,
            VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(3), IsReadOnly = _preview };
        name.LostKeyboardFocus += (_, _) =>
        {
            var value = name.Text.Trim();
            if (_editing == null) return;
            if (value.Length > 0) Change(() => FileModel.Profile.Name = value);
            name.Text = FileModel.Profile.Name;
        };
        bar.Children.Add(name);
        bar.Children.Add(Btn("↶", () => History(false)));
        bar.Children.Add(Btn("↷", () => History(true)));
        bar.Children.Add(Btn(T("Pionowo", "Portrait"), () => ChangePage(false,0), !_wide));
        bar.Children.Add(Btn(T("Poziomo", "Landscape"), () => ChangePage(true,0), _wide));
        bar.Children.Add(Btn(_preview ? T("Edytuj", "Edit") : T("Podgląd", "Preview"), () => { _preview = !_preview; Render(); }));
        bar.Children.Add(Btn(T("Zapisz", "Save"), Save, true));
        bar.Children.Add(Btn(T("Synchronizuj", "Sync"), () =>
        {
            Save();
            _chosen = FileModel;
            _editing = null;
            _tab = 2;
            Render();
        }));

        var content = new DockPanel();
        Workspace.Children.Add(content);
        if (!_preview)
        {
            var tools = Card(Palette(), 7);
            tools.Width = 162;
            DockTo(content, tools, Dock.Left);
            _properties = new StackPanel();
            var sidebar = Card(Scroll(_properties), 8);
            sidebar.Width = 209;
            DockTo(content, sidebar, Dock.Right);
            Inspect();
        }
        var tabs = new WrapPanel();
        DockTo(content, tabs, Dock.Bottom);
        for (int i = 0; i < Pages.Count; i++)
        {
            int index = i;
            var caption = Pages[i].Name.Length > 0 ? Pages[i].Name : T("Strona ", "Page ") + (i + 1);
            tabs.Children.Add(Btn(caption, () => ChangePage(_wide, index), i == _page));
        }
        if (!_preview && Pages.Count < 8)
            tabs.Children.Add(Btn("＋", () => Change(() => {
                Pages.Add(new());
                _page = Pages.Count - 1;
                _selected = null;
            }, true)));
        DockTo(content, Label((_wide ? "Tablet" : T("Telefon", "Phone")) +
            $"   ·   {FileModel.Columns(_wide)} " + T("kolumn  ·  dane przykładowe", "columns  ·  sample data"), 13, true), Dock.Top);
        _stage = new Grid { ClipToBounds = true };
        content.Children.Add(_stage);
        _canvas = new Canvas { Background = Ink("Bg"), AllowDrop = !_preview };
        _canvas.MouseLeftButtonDown += (_, e) =>
        {
            if (e.OriginalSource != _canvas || _preview) return;
            _selected = null;
            Draw();
            Inspect();
        };
        _canvas.Drop += (_, e) =>
        {
            if (_cell <= 0 || e.Data.GetData(typeof(WidgetSpec)) is not WidgetSpec spec) return;
            var pt = e.GetPosition(_canvas);
            Add(spec, (int)(pt.X / _cell), (int)(pt.Y / _cell));
        };
        _screen = Scroll(_canvas);
        _screen.VerticalScrollBarVisibility = ScrollBarVisibility.Visible;
        var frame = new Border
        {
            CornerRadius = new CornerRadius(19), BorderThickness = new Thickness(2),
            BorderBrush = Ink("SubText"), Background = Ink("Bg"), Padding = new Thickness(7),
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Child = _screen
        };
        _stage.Children.Add(frame);
        var stage = _stage;
        _stage.SizeChanged += (_, _) =>
        {
            if (stage != _stage || _editing == null) return;
            var ratio = _wide ? 1.6 : .49;
            var width = Math.Max(90, Math.Min(_stage.ActualWidth - 8, (_stage.ActualHeight - 8) * ratio));
            frame.Width = width;
            frame.Height = width / ratio;
            _cell = (width - 18 - SystemParameters.VerticalScrollBarWidth) / FileModel.Columns(_wide);
            Draw();
        };
    }

    private DockPanel Palette()
    {
        var box = new DockPanel();
        DockTo(box, Label(T("Widgety", "Widgets"), 18), Dock.Top);
        var search = new TextBox { Margin = new Thickness(3), ToolTip = T("Szukaj", "Search") };
        DockTo(box, search, Dock.Top);
        var list = new StackPanel();
        box.Children.Add(Scroll(list));
        void Filter()
        {
            list.Children.Clear();
            foreach (var spec in LayoutFile.Catalog)
            {
                if (!Title(spec.Type).Contains(search.Text.Trim(), StringComparison.CurrentCultureIgnoreCase)) continue;
                string group = spec.Type switch
                {
                    "cpu" => "System", "media" => T("Multimedia", "Media"),
                    "macros" => T("Sterowanie", "Controls"), "clock_digital" => T("Czas i dane", "Time and data"), _ => ""
                };
                if (group != "" && search.Text.Length == 0) list.Children.Add(Label(group, 13, true));
                var button = Btn(Title(spec.Type), () => Add(spec));
                button.FontSize = 12;
                button.HorizontalAlignment = HorizontalAlignment.Stretch;
                button.Padding = new Thickness(6,7,5,7);
                var parts = new DockPanel();
                var handle = Label("⠿", 14, true);
                handle.Margin = new Thickness(2,0,6,0);
                DockTo(parts, handle, Dock.Left);
                parts.Children.Add(new TextBlock { Text = Title(spec.Type), TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center });
                button.Content = parts;
                button.HorizontalContentAlignment = HorizontalAlignment.Left;
                button.ToolTip = T("Kliknij lub przeciągnij", "Click or drag");
                Point? start = null;
                button.PreviewMouseLeftButtonDown += (_, e) => start = e.GetPosition(button);
                button.PreviewMouseMove += (_, e) =>
                {
                    if (start is not { } pt || e.LeftButton != MouseButtonState.Pressed ||
                        (e.GetPosition(button) - pt).Length < 6) return;
                    start = null;
                    button.ReleaseMouseCapture();
                    DragDrop.DoDragDrop(button, new DataObject(typeof(WidgetSpec), spec), DragDropEffects.Copy);
                };
                list.Children.Add(button);
            }
        }
        search.TextChanged += (_, _) => Filter();
        Filter();
        return box;
    }

    private void Add(WidgetSpec spec, int? col = null, int? row = null)
    {
        int f = FileModel.Fine ? 2 : 1;
        var tile = new Tile { Type = spec.Type, W = spec.W * f, H = spec.H * f };
        if (spec.Type == "chart") tile.Options["metric"] = "cpu";
        if (col != null) col = Math.Clamp(col.Value, 0, FileModel.Columns(_wide) - tile.W);
        Insert(tile, col, row);
    }

    private void Insert(Tile tile, int? col = null, int? row = null)
    {
        Change(() =>
        {
            if (!FileModel.Place(Page, _wide, tile, col, row)) { Blocked(); return; }
            _selected = tile.Id;
        });
        if (_selected == tile.Id) _screen.ScrollToVerticalOffset(tile.Row * _cell);
    }

    private void Blocked() => Status.Text = T("Sprawdź rozmiar i wolne miejsce na siatce.", "Check widget size and available space.");

    private void Move(Tile tile, int x, int y, int w, int h)
    {
        if (!FileModel.Fits(Page, _wide, tile, x, y, w, h)) { Draw(); Blocked(); return; }
        Change(() => { tile.Col = x; tile.Row = y; tile.W = w; tile.H = h; });
        Draw();
    }

    private void Draw()
    {
        if (_cell <= 0 || _editing == null) return;
        _canvas.Children.Clear();
        _canvas.Width = _cell * FileModel.Columns(_wide);
        _canvas.Height = _cell * (Page.Widgets.Select(t => t.Row + t.H).DefaultIfEmpty(0).Max() + (_preview ? 0 : 6));
        if (!_preview)
        {
            var dots = new DrawingBrush(new GeometryDrawing(Ink("SubText"), null, new EllipseGeometry(new Point(2,2),1,1)))
            {
                TileMode = TileMode.Tile, ViewportUnits = BrushMappingMode.Absolute, Viewport = new Rect(0,0,_cell,_cell),
                ViewboxUnits = BrushMappingMode.Absolute, Viewbox = new Rect(0,0,_cell,_cell), Opacity = .45
            };
            _canvas.Background = dots;
        }
        foreach (var tile in Page.Widgets)
        {
            var box = TilePreview(tile, _cell);
            _canvas.Children.Add(box);
            if (_preview) continue;
            bool selected = tile == Selection;
            if (selected) box.BorderBrush = Ink("Accent");
            var layer = (Grid)box.Child;
            void Handle(bool resize)
            {
                var grip = new Thumb { Background = Brushes.Transparent, BorderThickness = new Thickness(0),
                    Cursor = resize ? Cursors.SizeNWSE : Cursors.SizeAll,
                    Template = (ControlTemplate)FindResource("BoardGrip") };
                if (resize)
                {
                    grip.Width = grip.Height = 15;
                    grip.Background = Ink("Accent");
                    grip.HorizontalAlignment = HorizontalAlignment.Right;
                    grip.VerticalAlignment = VerticalAlignment.Bottom;
                }
                layer.Children.Add(grip);
                Point start = default;
                int dx = 0, dy = 0;
                grip.DragStarted += (_, _) =>
                {
                    start = Mouse.GetPosition(_canvas);
                    dx = dy = 0;
                    _selected = tile.Id;
                    box.BorderBrush = Ink("Accent");
                    Panel.SetZIndex(box, 1);
                };
                grip.DragDelta += (_, _) =>
                {
                    var offset = Mouse.GetPosition(_canvas) - start;
                    dx = (int)Math.Round(offset.X / _cell);
                    dy = (int)Math.Round(offset.Y / _cell);
                    if (resize)
                    {
                        box.Width = Math.Max(15, (tile.W + dx) * _cell - 6);
                        box.Height = Math.Max(15, (tile.H + dy) * _cell - 6);
                    }
                    else box.RenderTransform = new TranslateTransform(dx * _cell, dy * _cell);
                };
                grip.DragCompleted += (_, e) =>
                {
                    if (!e.Canceled) Move(tile, tile.Col + (resize ? 0 : dx), tile.Row + (resize ? 0 : dy),
                        tile.W + (resize ? dx : 0), tile.H + (resize ? dy : 0));
                    else Draw();
                    Inspect();
                };
            }
            Handle(false);
            if (selected) Handle(true);
        }
    }
}
