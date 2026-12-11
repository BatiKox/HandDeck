using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HandDeck.App.Localization;
using HandDeck.App.Services;
using HandDeck.Core.Macros;
using Microsoft.Win32;

namespace HandDeck.App.ViewModels;

public sealed record PaletteColor(string Hex);

public sealed record ActionTypeOption(string Type, string Label);

public partial class MacrosViewModel : ObservableObject
{
    public static readonly string[] IconKeys =
    [
        "star", "launch", "folder", "web", "keyboard", "lock", "logout", "sleep", "power", "restart", "desktop", "screenshot",
        "music", "play", "game", "code", "mail", "chat", "video", "settings", "home", "work", "download", "calendar",
    ];

    public static readonly IReadOnlyList<PaletteColor> Palette =
        new[] { "#19D3C5", "#3884FF", "#8B5CF6", "#EC4899", "#FF5C6C", "#FFB84D", "#3DDC97", "#94A3B8" }.Select(c => new PaletteColor(c)).ToList();

    private readonly AppHost _host;
    private readonly DispatcherTimer _saveTimer = new() { Interval = TimeSpan.FromMilliseconds(400) };
    private bool _suppress;

    public MacrosViewModel(AppHost host)
    {
        _host = host;
        _saveTimer.Tick += (_, _) => { _saveTimer.Stop(); _host.Macros.Save(); };
        _macrosEnabled = host.Settings.MacrosEnabled;
        LoadProfiles();
        Loc.Instance.PropertyChanged += (_, _) => { RebuildActionTypes(); SelectedButton?.RefreshLabels(); StatusText = StatusText; };
        RebuildActionTypes();
    }

    public ObservableCollection<ProfileViewModel> Profiles { get; } = [];
    public ObservableCollection<NodeItem> Nodes { get; } = [];
    public ObservableCollection<ActionTypeOption> ActionTypes { get; } = [];

    [ObservableProperty] private ProfileViewModel? _selectedProfile;
    [ObservableProperty] private NodeItem? _selectedNode;
    [ObservableProperty] private ButtonViewModel? _selectedButton;
    [ObservableProperty] private FolderViewModel? _selectedFolder;
    [ObservableProperty] private ActionTypeOption? _newActionType;
    [ObservableProperty] private bool _macrosEnabled;
    [ObservableProperty] private string _statusText = "";

    public bool HasProfile => SelectedProfile is not null;
    public bool HasButton => SelectedButton is not null;
    public bool HasFolder => SelectedFolder is not null;
    public bool HasSelection => HasButton || HasFolder;

    // ------------------------------------------------------------------ profile

    private void LoadProfiles()
    {
        Profiles.Clear();
        foreach (var p in _host.Macros.Library.Profiles) Profiles.Add(new ProfileViewModel(p, MarkDirty));
        SelectedProfile = Profiles.FirstOrDefault();
    }

    partial void OnSelectedProfileChanged(ProfileViewModel? value)
    {
        OnPropertyChanged(nameof(HasProfile));
        RebuildNodes();
    }

    [RelayCommand]
    private void AddProfile()
    {
        if (Profiles.Count >= MacroValidator.MaxProfiles) { StatusText = Loc.Instance["macro.limit"]; return; }
        var p = new MacroProfile { Name = Loc.Instance.Format("macro.newprofile", Profiles.Count + 1) };
        _host.Macros.Library.Profiles.Add(p);
        var vm = new ProfileViewModel(p, MarkDirty);
        Profiles.Add(vm);
        SelectedProfile = vm;
        MarkDirty();
    }

    [RelayCommand]
    private void DeleteProfile()
    {
        if (SelectedProfile is not { } pvm) return;
        var p = pvm.Model;
        if (MessageBox.Show(Loc.Instance.Format("macro.deleteprofile.confirm", p.Name), "HandDeck", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        _host.Macros.Library.Profiles.Remove(p);
        var i = Profiles.IndexOf(pvm);
        Profiles.Remove(pvm);
        SelectedProfile = Profiles.Count > 0 ? Profiles[Math.Min(i, Profiles.Count - 1)] : null;
        MarkDirty();
    }

    // ------------------------------------------------------------------ elementy profilu

    private void RebuildNodes(object? keepModel = null)
    {
        Nodes.Clear();
        if (SelectedProfile?.Model is { } p)
        {
            foreach (var b in p.Buttons) Nodes.Add(new NodeItem(b, b.Name, b.Color, 0, false));
            foreach (var f in p.Folders)
            {
                Nodes.Add(new NodeItem(f, "📁 " + f.Name, f.Color, 0, true));
                foreach (var b in f.Buttons) Nodes.Add(new NodeItem(b, b.Name, b.Color, 1, false));
            }
        }
        SelectedNode = keepModel is null ? null : Nodes.FirstOrDefault(n => ReferenceEquals(n.Model, keepModel));
    }

    partial void OnSelectedNodeChanged(NodeItem? value)
    {
        SelectedButton = value?.Model is MacroButton b ? new ButtonViewModel(b, OnEdited) : null;
        SelectedFolder = value?.Model is MacroFolder f ? new FolderViewModel(f, OnEdited) : null;
        OnPropertyChanged(nameof(HasButton));
        OnPropertyChanged(nameof(HasFolder));
        OnPropertyChanged(nameof(HasSelection));
        StatusText = "";
    }

    /// <summary>Edycja pól: zapis z opóźnieniem + odświeżenie listy (nazwy/kolory).</summary>
    private void OnEdited()
    {
        MarkDirty();
        if (SelectedNode is { } n && !_suppress)
        {
            var i = Nodes.IndexOf(n);
            if (i < 0) return;
            var updated = n.Model switch
            {
                MacroButton b => n with { Title = b.Name, Color = b.Color },
                MacroFolder f => n with { Title = "📁 " + f.Name, Color = f.Color },
                _ => n,
            };
            if (updated.Title == n.Title && updated.Color == n.Color) return;
            _suppress = true;
            Nodes[i] = updated;
            SelectedNode = updated;
            _suppress = false;
        }
    }

    private void MarkDirty()
    {
        _saveTimer.Stop();
        _saveTimer.Start();
    }

    [RelayCommand]
    private void AddButton()
    {
        if (SelectedProfile?.Model is not { } p) return;
        var target = SelectedNode?.Model is MacroFolder f ? f.Buttons : SelectedNode?.Model is MacroButton sb && p.Folders.FirstOrDefault(x => x.Buttons.Contains(sb)) is { } parent ? parent.Buttons : p.Buttons;
        if (target.Count >= MacroValidator.MaxButtonsPerProfile) { StatusText = Loc.Instance["macro.limit"]; return; }
        var b = new MacroButton { Name = Loc.Instance.Format("macro.newbutton", p.AllButtons.Count() + 1) };
        target.Add(b);
        RebuildNodes(b);
        MarkDirty();
    }

    [RelayCommand]
    private void AddFolder()
    {
        if (SelectedProfile?.Model is not { } p) return;
        if (p.Folders.Count >= MacroValidator.MaxFolders) { StatusText = Loc.Instance["macro.limit"]; return; }
        var f = new MacroFolder { Name = Loc.Instance.Format("macro.newfolder", p.Folders.Count + 1) };
        p.Folders.Add(f);
        RebuildNodes(f);
        MarkDirty();
    }

    [RelayCommand]
    private void DeleteNode()
    {
        if (SelectedProfile?.Model is not { } p || SelectedNode is not { } n) return;
        var name = n.Model is MacroButton b0 ? b0.Name : ((MacroFolder)n.Model).Name;
        if (MessageBox.Show(Loc.Instance.Format("macro.delete.confirm", name), "HandDeck", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        if (n.Model is MacroButton b)
        {
            p.Buttons.Remove(b);
            foreach (var f in p.Folders) f.Buttons.Remove(b);
        }
        else if (n.Model is MacroFolder folder) p.Folders.Remove(folder);
        RebuildNodes();
        MarkDirty();
    }

    [RelayCommand]
    private void MoveNode(string direction)
    {
        if (SelectedProfile?.Model is not { } p || SelectedNode is not { } n) return;
        var delta = direction == "up" ? -1 : 1;
        static bool Move<T>(List<T> list, T item, int d)
        {
            var i = list.IndexOf(item);
            var j = i + d;
            if (i < 0 || j < 0 || j >= list.Count) return false;
            list.RemoveAt(i);
            list.Insert(j, item);
            return true;
        }
        var moved = false;
        if (n.Model is MacroButton b)
        {
            moved = Move(p.Buttons, b, delta);
            if (!moved) foreach (var f in p.Folders) if (f.Buttons.Contains(b)) moved = Move(f.Buttons, b, delta);
        }
        else if (n.Model is MacroFolder fo) moved = Move(p.Folders, fo, delta);
        if (!moved) return;
        RebuildNodes(n.Model);
        MarkDirty();
    }

    // ------------------------------------------------------------------ akcje, ikony, kolory

    private void RebuildActionTypes()
    {
        var selected = NewActionType?.Type;
        ActionTypes.Clear();
        foreach (var t in MacroActionTypes.All) ActionTypes.Add(new ActionTypeOption(t, Loc.Instance["act." + t]));
        NewActionType = ActionTypes.FirstOrDefault(a => a.Type == selected) ?? ActionTypes[0];
    }

    [RelayCommand]
    private void AddAction()
    {
        if (SelectedButton is not { } b || NewActionType is not { } t) return;
        if (b.Model.Actions.Count >= MacroValidator.MaxActions) { StatusText = Loc.Instance["macro.limit"]; return; }
        b.AddAction(t.Type);
    }

    [RelayCommand] private void RemoveAction() => SelectedButton?.RemoveSelectedAction();

    [RelayCommand] private void MoveAction(string direction) => SelectedButton?.MoveSelectedAction(direction == "up" ? -1 : 1);

    [RelayCommand] private void AddChoice() => SelectedButton?.SelectedAction?.AddChoice();

    [RelayCommand] private void RemoveChoice() => SelectedButton?.SelectedAction?.RemoveSelectedChoice();

    [RelayCommand]
    private void BrowseProgram()
    {
        if (SelectedButton?.SelectedAction is not { IsLaunch: true } a) return;
        var dlg = new OpenFileDialog { Filter = Loc.Instance["macro.filter.programs"] + "|*.exe;*.lnk;*.bat;*.cmd", CheckFileExists = true };
        if (dlg.ShowDialog() == true) a.Path = dlg.FileName;
    }

    [RelayCommand]
    private void BrowseFolder()
    {
        if (SelectedButton?.SelectedAction is not { IsFolder: true } a) return;
        var dlg = new OpenFolderDialog();
        if (dlg.ShowDialog() == true) a.Path = dlg.FolderName;
    }

    [RelayCommand]
    private void ImportIcon()
    {
        if (SelectedButton is not { } b) return;
        var dlg = new OpenFileDialog { Filter = "PNG|*.png", CheckFileExists = true };
        if (dlg.ShowDialog() != true) return;
        try
        {
            var id = _host.Macros.ImportIcon(File.ReadAllBytes(dlg.FileName));
            if (id is null) { StatusText = Loc.Instance["macro.icon.invalid"]; return; }
            b.SetCustomIcon(id);
            StatusText = Loc.Instance["macro.icon.ok"];
        }
        catch (IOException ex) { StatusText = ex.Message; }
    }

    [RelayCommand] private void ClearIcon() => SelectedButton?.SetCustomIcon(null);

    [RelayCommand]
    private void ApplyColor(string hex)
    {
        if (SelectedButton is { } b) b.Color = hex;
        else if (SelectedFolder is { } f) f.Color = hex;
    }

    // ------------------------------------------------------------------ test i wyłącznik

    [RelayCommand]
    private async Task TestButton()
    {
        if (SelectedButton is not { } vm) return;
        _saveTimer.Stop();
        _host.Macros.Save();
        var b = vm.Model;
        if (b.RequireConfirmation || b.IsDangerous)
        {
            if (MessageBox.Show(Loc.Instance.Format("macro.test.confirm", b.Name), "HandDeck", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        }
        var result = await _host.Macros.RunAsync(b.Id, confirmed: true, Loc.Instance["macro.source.pc"]);
        StatusText = result.Status switch
        {
            MacroRunStatus.Started => Loc.Instance.Format("macro.test.started", b.Name),
            MacroRunStatus.Disabled => Loc.Instance["macro.test.disabled"],
            MacroRunStatus.Busy => Loc.Instance["macro.test.busy"],
            MacroRunStatus.Invalid => Loc.Instance.Format("macro.invalid", Loc.Instance.Error(result.Error ?? "")),
            _ => Loc.Instance["macro.test.notfound"],
        };
    }

    partial void OnMacrosEnabledChanged(bool value)
    {
        _host.Settings.MacrosEnabled = value;
        _host.SaveSettings();
        _host.Macros.Save(); // rozgłasza telefonom zmianę flagi Enabled
    }
}
