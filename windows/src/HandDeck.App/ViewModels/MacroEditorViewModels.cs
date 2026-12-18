using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using HandDeck.App.Localization;
using HandDeck.Core.Macros;

namespace HandDeck.App.ViewModels;

/// <summary>Klawisz główny wybierany w edytorze skrótu (kod klawisza wirtualnego Windows).</summary>
public sealed record KeyOption(string Name, int Vk)
{
    public static readonly IReadOnlyList<KeyOption> All = Build();

    private static List<KeyOption> Build()
    {
        var l = new List<KeyOption>();
        for (var c = 'A'; c <= 'Z'; c++) l.Add(new KeyOption(c.ToString(), c));
        for (var c = '0'; c <= '9'; c++) l.Add(new KeyOption(c.ToString(), c));
        for (var i = 1; i <= 12; i++) l.Add(new KeyOption($"F{i}", 0x6F + i));
        l.AddRange([
            new("Esc", 0x1B), new("Tab", 0x09), new("Enter", 0x0D), new("Space", 0x20), new("Backspace", 0x08),
            new("Delete", 0x2E), new("Insert", 0x2D), new("Home", 0x24), new("End", 0x23), new("Page Up", 0x21), new("Page Down", 0x22),
            new("←", 0x25), new("↑", 0x26), new("→", 0x27), new("↓", 0x28), new("Print Screen", 0x2C),
            new("Media: Play/Pause", 0xB3), new("Media: Next", 0xB0), new("Media: Previous", 0xB1), new("Media: Stop", 0xB2),
            new("Volume Up", 0xAF), new("Volume Down", 0xAE), new("Volume Mute", 0xAD),
        ]);
        return l;
    }

    public static readonly int[] Modifiers = [0x11, 0x10, 0x12, 0x5B];
}

/// <summary>Jedna opcja wyboru (URL lub folder) zatwierdzona na komputerze.</summary>
public partial class ChoiceViewModel : ObservableObject
{
    private readonly Action _changed;
    private readonly bool _isUrl;
    private bool _loading = true;

    public ChoiceViewModel(MacroChoice model, Action changed, bool isUrl)
    {
        Model = model;
        _changed = changed;
        _isUrl = isUrl;
        _label = model.Label;
        _value = isUrl ? (model.Url ?? "") : (model.Path ?? "");
        _loading = false;
    }

    public MacroChoice Model { get; }
    public bool IsUrl => _isUrl;

    [ObservableProperty] private string _label = "";
    [ObservableProperty] private string _value = "";

    partial void OnLabelChanged(string value) => Update(() => Model.Label = value.Trim());
    partial void OnValueChanged(string value) => Update(() =>
    {
        if (_isUrl) Model.Url = value.Trim();
        else Model.Path = value.Trim();
    });

    private void Update(Action write)
    {
        if (_loading) return;
        write();
        _changed();
    }
}

/// <summary>Akcja w edytorze: pola zależne od typu, zapisywane w modelu przy każdej zmianie.</summary>
public partial class ActionViewModel : ObservableObject
{
    private readonly Action _changed;
    private bool _loading = true;

    public ActionViewModel(MacroAction model, Action changed)
    {
        Model = model;
        _changed = changed;
        _path = model.Path ?? "";
        _args = model.Args ?? "";
        _url = model.Url ?? "";
        _delayMs = model.DelayMs;
        var keys = model.Keys ?? [];
        _ctrl = keys.Contains(0x11);
        _shift = keys.Contains(0x10);
        _alt = keys.Contains(0x12);
        _win = keys.Contains(0x5B);
        var main = keys.FirstOrDefault(k => !KeyOption.Modifiers.Contains(k));
        _mainKey = KeyOption.All.FirstOrDefault(o => o.Vk == main);
        Model.Choices ??= [];
        foreach (var c in Model.Choices) Choices.Add(new ChoiceViewModel(c, OnChoiceEdited, IsUrlPick));
        _loading = false;
    }

    public MacroAction Model { get; }
    public string Type => Model.Type;
    public string TypeLabel => Loc.Instance["act." + Model.Type];

    public bool IsLaunch => Type == MacroActionTypes.Launch;
    public bool IsFolder => Type == MacroActionTypes.Folder;
    public bool IsUrl => Type == MacroActionTypes.Url;
    public bool IsUrlPick => Type == MacroActionTypes.UrlPick;
    public bool IsFolderPick => Type == MacroActionTypes.FolderPick;
    public bool IsPick => IsUrlPick || IsFolderPick;
    public bool IsKeys => Type == MacroActionTypes.Keys;
    public bool IsDelay => Type == MacroActionTypes.Delay;
    public bool HasPath => IsLaunch || IsFolder;
    public bool NoParameters => !(IsLaunch || IsFolder || IsUrl || IsKeys || IsDelay || IsPick);
    public ObservableCollection<ChoiceViewModel> Choices { get; } = [];
    [ObservableProperty] private ChoiceViewModel? _selectedChoice;

    [ObservableProperty] private string _path = "";
    [ObservableProperty] private string _args = "";
    [ObservableProperty] private string _url = "";
    [ObservableProperty] private int _delayMs;
    [ObservableProperty] private bool _ctrl;
    [ObservableProperty] private bool _shift;
    [ObservableProperty] private bool _alt;
    [ObservableProperty] private bool _win;
    [ObservableProperty] private KeyOption? _mainKey;

    public string Summary => Type switch
    {
        MacroActionTypes.Launch => $"{TypeLabel}: {System.IO.Path.GetFileName(Path)}",
        MacroActionTypes.Folder => $"{TypeLabel}: {Path}",
        MacroActionTypes.Url => $"{TypeLabel}: {Url}",
        MacroActionTypes.UrlPick or MacroActionTypes.FolderPick => $"{TypeLabel}: {Choices.Count}",
        MacroActionTypes.Keys => $"{TypeLabel}: {KeysText}",
        MacroActionTypes.Delay => $"{TypeLabel}: {DelayMs} ms",
        _ => TypeLabel,
    };

    public void AddChoice()
    {
        if (!IsPick || Model.Choices!.Count >= MacroValidator.MaxChoices) return;
        var c = new MacroChoice { Label = Loc.Instance.Format("macro.newchoice", Model.Choices.Count + 1) };
        if (IsUrlPick) c.Url = "https://";
        else c.Path = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        Model.Choices.Add(c);
        var vm = new ChoiceViewModel(c, OnChoiceEdited, IsUrlPick);
        Choices.Add(vm);
        SelectedChoice = vm;
        OnChoiceEdited();
    }

    public void RemoveSelectedChoice()
    {
        if (SelectedChoice is not { } c) return;
        var i = Choices.IndexOf(c);
        Model.Choices!.Remove(c.Model);
        Choices.Remove(c);
        SelectedChoice = Choices.Count > 0 ? Choices[Math.Min(i, Choices.Count - 1)] : null;
        OnChoiceEdited();
    }

    private void OnChoiceEdited()
    {
        OnPropertyChanged(nameof(Summary));
        OnPropertyChanged(nameof(Error));
        _changed();
    }

    public string KeysText => string.Join("+", new[] { Ctrl ? "Ctrl" : null, Shift ? "Shift" : null, Alt ? "Alt" : null, Win ? "Win" : null, MainKey?.Name }.Where(s => s is not null));

    public string? Error => MacroValidator.ValidateAction(Model) is { } code ? Loc.Instance.Error(code) : null;

    partial void OnPathChanged(string value) => Update(() => Model.Path = value);
    partial void OnArgsChanged(string value) => Update(() => Model.Args = string.IsNullOrWhiteSpace(value) ? null : value);
    partial void OnUrlChanged(string value) => Update(() => Model.Url = value);
    partial void OnDelayMsChanged(int value) => Update(() => Model.DelayMs = Math.Clamp(value, 0, MacroValidator.MaxDelayMs));
    partial void OnCtrlChanged(bool value) => UpdateKeys();
    partial void OnShiftChanged(bool value) => UpdateKeys();
    partial void OnAltChanged(bool value) => UpdateKeys();
    partial void OnWinChanged(bool value) => UpdateKeys();
    partial void OnMainKeyChanged(KeyOption? value) => UpdateKeys();

    private void UpdateKeys() => Update(() =>
    {
        var keys = new List<int>();
        if (Ctrl) keys.Add(0x11);
        if (Shift) keys.Add(0x10);
        if (Alt) keys.Add(0x12);
        if (Win) keys.Add(0x5B);
        if (MainKey is { } k) keys.Add(k.Vk);
        Model.Keys = keys;
    });

    private void Update(Action write)
    {
        if (_loading) return;
        write();
        OnPropertyChanged(nameof(Summary));
        OnPropertyChanged(nameof(KeysText));
        OnPropertyChanged(nameof(Error));
        _changed();
    }

    public void RefreshLabels()
    {
        OnPropertyChanged(nameof(TypeLabel));
        OnPropertyChanged(nameof(Summary));
    }
}

public partial class ButtonViewModel : ObservableObject
{
    private readonly Action _changed;
    private bool _loading = true;

    public ButtonViewModel(MacroButton model, Action changed)
    {
        Model = model;
        _changed = changed;
        _name = model.Name;
        _iconKey = model.IconKey;
        _color = model.Color;
        _requireConfirmation = model.RequireConfirmation;
        foreach (var a in model.Actions) Actions.Add(new ActionViewModel(a, OnActionEdited));
        _loading = false;
    }

    public MacroButton Model { get; }
    public ObservableCollection<ActionViewModel> Actions { get; } = [];

    [ObservableProperty] private string _name = "";
    [ObservableProperty] private string _iconKey = "star";
    [ObservableProperty] private string _color = "#19D3C5";
    [ObservableProperty] private bool _requireConfirmation;
    [ObservableProperty] private ActionViewModel? _selectedAction;

    public bool HasCustomIcon => Model.CustomIconId is not null;
    public bool IsDangerous => Model.IsDangerous;
    public bool ColorValid => MacroValidator.IsValidColor(Color);
    public string ValidationText => MacroValidator.ValidateButton(Model) is { } e ? Loc.Instance.Format("macro.invalid", Loc.Instance.Error(e)) : "";

    partial void OnNameChanged(string value) => Edit(() => Model.Name = value.Trim());
    partial void OnIconKeyChanged(string value) => Edit(() => Model.IconKey = value);
    partial void OnColorChanged(string value) => Edit(() => { if (MacroValidator.IsValidColor(value)) Model.Color = value; OnPropertyChanged(nameof(ColorValid)); });
    partial void OnRequireConfirmationChanged(bool value) => Edit(() => Model.RequireConfirmation = value);

    public void SetCustomIcon(string? id)
    {
        Model.CustomIconId = id;
        OnPropertyChanged(nameof(HasCustomIcon));
        _changed();
    }

    public ActionViewModel AddAction(string type)
    {
        var a = new MacroAction { Type = type };
        if (type == MacroActionTypes.Delay) a.DelayMs = 500;
        if (type == MacroActionTypes.Keys) a.Keys = [];
        if (MacroActionTypes.IsPick(type))
        {
            a.Choices =
            [
                type == MacroActionTypes.UrlPick
                    ? new MacroChoice { Label = "Example", Url = "https://example.com" }
                    : new MacroChoice { Label = "Home", Path = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) },
            ];
        }
        Model.Actions.Add(a);
        var vm = new ActionViewModel(a, OnActionEdited);
        Actions.Add(vm);
        SelectedAction = vm;
        // akcje wyłączające/restartujące/wylogowujące: potwierdzenie domyślnie włączone (zmiana tylko świadomie)
        if (MacroActionTypes.Power.Contains(type)) RequireConfirmation = true;
        AfterActionsChanged();
        return vm;
    }

    public void RemoveSelectedAction()
    {
        if (SelectedAction is not { } a) return;
        var i = Actions.IndexOf(a);
        Model.Actions.Remove(a.Model);
        Actions.Remove(a);
        SelectedAction = Actions.Count > 0 ? Actions[Math.Min(i, Actions.Count - 1)] : null;
        AfterActionsChanged();
    }

    public void MoveSelectedAction(int delta)
    {
        if (SelectedAction is not { } a) return;
        var i = Actions.IndexOf(a);
        var j = i + delta;
        if (j < 0 || j >= Actions.Count) return;
        Actions.Move(i, j);
        Model.Actions.RemoveAt(i);
        Model.Actions.Insert(j, a.Model);
        SelectedAction = a;
        AfterActionsChanged();
    }

    private void OnActionEdited() => AfterActionsChanged();

    private void AfterActionsChanged()
    {
        OnPropertyChanged(nameof(IsDangerous));
        OnPropertyChanged(nameof(ValidationText));
        _changed();
    }

    private void Edit(Action write)
    {
        if (_loading) return;
        write();
        OnPropertyChanged(nameof(ValidationText));
        _changed();
    }

    public void RefreshLabels()
    {
        foreach (var a in Actions) a.RefreshLabels();
        OnPropertyChanged(nameof(ValidationText));
    }
}

public partial class FolderViewModel : ObservableObject
{
    private readonly Action _changed;
    private bool _loading = true;

    public FolderViewModel(MacroFolder model, Action changed)
    {
        Model = model;
        _changed = changed;
        _name = model.Name;
        _iconKey = model.IconKey;
        _color = model.Color;
        _loading = false;
    }

    public MacroFolder Model { get; }

    [ObservableProperty] private string _name = "";
    [ObservableProperty] private string _iconKey = "folder";
    [ObservableProperty] private string _color = "#3884FF";

    public bool ColorValid => MacroValidator.IsValidColor(Color);

    partial void OnNameChanged(string value) => Edit(() => Model.Name = value.Trim());
    partial void OnIconKeyChanged(string value) => Edit(() => Model.IconKey = value);
    partial void OnColorChanged(string value) => Edit(() => { if (MacroValidator.IsValidColor(value)) Model.Color = value; OnPropertyChanged(nameof(ColorValid)); });

    private void Edit(Action write)
    {
        if (_loading) return;
        write();
        _changed();
    }
}

/// <summary>Kafelek przycisku lub folderu wraz z nazwą folderu nadrzędnego.</summary>
public sealed class NodeItem : ObservableObject
{
    private readonly Func<string, byte[]?> _readIcon;
    private string? _iconId;
    public object Model { get; }
    private readonly MacroFolder? _parent;
    public string? ParentName => _parent?.Name;
    public string Title => Model is MacroButton b ? b.Name : ((MacroFolder)Model).Name;
    public string Color => Model is MacroButton b ? b.Color : ((MacroFolder)Model).Color;
    public string Glyph => (Model is MacroButton b ? b.IconKey : ((MacroFolder)Model).IconKey) switch
    {
        "launch" => "\uE8A7", "folder" => "\uE8B7", "web" => "\uE774", "keyboard" => "\uE765",
        "lock" => "\uE72E", "logout" => "\uE8AC", "sleep" => "\uE708", "power" => "\uE7E8",
        "restart" => "\uE777", "desktop" => "\uE7F4", "screenshot" => "\uE722", "music" => "\uE8D6",
        "play" => "\uE768", "game" => "\uE7FC", "code" => "\uE943", "mail" => "\uE715",
        "chat" => "\uE8BD", "video" => "\uE714", "settings" => "\uE713", "home" => "\uE80F",
        "work" => "\uE821", "download" => "\uE896", "calendar" => "\uE787", _ => "\uE734"
    };
    public System.Windows.Media.Imaging.BitmapImage? Image { get; private set; }

    public NodeItem(object model, Func<string, byte[]?> readIcon, MacroFolder? parent = null)
    {
        Model = model;
        _readIcon = readIcon;
        _parent = parent;
        Refresh();
    }

    public void Refresh()
    {
        var id = (Model as MacroButton)?.CustomIconId;
        if (_iconId != id)
        {
            _iconId = id;
            Image = null;
            try
            {
                if (id != null && _readIcon(id) is { } bytes)
                {
                    using var stream = new System.IO.MemoryStream(bytes);
                    var icon = new System.Windows.Media.Imaging.BitmapImage();
                    icon.BeginInit();
                    icon.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
                    icon.DecodePixelWidth = 72;
                    icon.StreamSource = stream;
                    icon.EndInit();
                    icon.Freeze();
                    Image = icon;
                }
            }
            catch (Exception ex) when (ex is System.IO.IOException or FormatException or NotSupportedException or UnauthorizedAccessException)
            {
                // A missing or unreadable PNG falls back to the built-in glyph.
            }
        }
        OnPropertyChanged(string.Empty);
    }
}

public partial class ProfileViewModel : ObservableObject
{
    private readonly Action _changed;
    private bool _loading = true;

    public ProfileViewModel(MacroProfile model, Action changed)
    {
        Model = model;
        _changed = changed;
        _name = model.Name;
        _loading = false;
    }

    public MacroProfile Model { get; }

    [ObservableProperty] private string _name = "";

    partial void OnNameChanged(string value)
    {
        if (_loading) return;
        Model.Name = value.Trim();
        _changed();
    }
}
