using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HandDeck.App.Localization;
using HandDeck.App.Services;
using HandDeck.Core.Protocol;
using HandDeck.Platform;

namespace HandDeck.App.ViewModels;

public partial class SettingsViewModel : ObservableObject
{
    private readonly AppHost _host;
    private bool _loading = true;
    [ObservableProperty] private bool _networkExpanded;

    public SettingsViewModel(AppHost host)
    {
        _host = host;
        var s = host.Settings;
        _autoStart = AutostartService.IsEnabled();
        s.AutoStart = _autoStart;
        _startHidden = s.StartHidden;
        _closeToTray = s.CloseBehavior == "hide";
        _accentIndex = s.AccentIndex;
        _langAuto = s.Language == "auto";
        _langPl = s.Language == "pl";
        _langEn = s.Language == "en";
        _interval = s.StatsIntervalMs;
        _portText = s.Port.ToString();
        _computerName = s.ComputerName;
        _discovery = s.DiscoveryEnabled;
        _elevatedSensors = s.ElevatedSensors;
        _loading = false;
        host.AdaptiveSensors.StateChanged += () => Ui.Post(RefreshElevatedStatus);
        RefreshElevatedStatus();
        RefreshFirewall();
        Loc.Instance.PropertyChanged += (_, _) => { RefreshFirewall(); RefreshElevatedStatus(); };
    }

    [ObservableProperty] private bool _autoStart;
    [ObservableProperty] private bool _startHidden;
    [ObservableProperty] private bool _closeToTray;
    [ObservableProperty] private int _accentIndex;
    public string[] Accents => App.Accents;
    partial void OnAccentIndexChanged(int value)
    {
        if (_loading || value < 0 || value >= Accents.Length) return;
        _host.Settings.AccentIndex = value;
        App.ApplyTheme(_host.Settings.Theme);
        Save();
    }
    [ObservableProperty] private bool _langAuto;
    [ObservableProperty] private bool _langPl;
    [ObservableProperty] private bool _langEn;
    [ObservableProperty] private int _interval;
    [ObservableProperty] private string _portText = "";
    [ObservableProperty] private string _computerName = "";
    [ObservableProperty] private bool _discovery;
    [ObservableProperty] private bool _elevatedSensors;
    [ObservableProperty] private string _elevatedStatus = "";
    [ObservableProperty] private string _message = "";
    [ObservableProperty] private string _firewallStatus = "";
    [ObservableProperty] private bool _firewallOk;

    public bool CloseExit
    {
        get => !CloseToTray;
        set => CloseToTray = !value;
    }

    public bool ThemeLight { get => _host.Settings.Theme == "light"; set { if (value) SetTheme("light"); } }
    public bool ThemeDark { get => _host.Settings.Theme == "dark"; set { if (value) SetTheme("dark"); } }
    public bool ThemeSystem { get => _host.Settings.Theme == "system"; set { if (value) SetTheme("system"); } }

    public bool Interval500 { get => Interval == 500; set { if (value) Interval = 500; } }
    public bool Interval1000 { get => Interval == 1000; set { if (value) Interval = 1000; } }
    public bool Interval2000 { get => Interval == 2000; set { if (value) Interval = 2000; } }
    public bool Interval5000 { get => Interval == 5000; set { if (value) Interval = 5000; } }

    partial void OnAutoStartChanged(bool value)
    {
        if (_loading) return;
        try
        {
            AutostartService.Set(value);
            _host.Settings.AutoStart = value;
            Save();
        }
        catch (Exception ex)
        {
            Message = ex.Message;
            _host.Log.Add(Core.Logging.LogCategory.Error, $"Autostart: {ex.Message}");
        }
    }

    partial void OnStartHiddenChanged(bool value) { if (!_loading) { _host.Settings.StartHidden = value; Save(); } }

    partial void OnCloseToTrayChanged(bool value)
    {
        OnPropertyChanged(nameof(CloseExit));
        if (!_loading) { _host.Settings.CloseBehavior = value ? "hide" : "exit"; Save(); }
    }

    private void SetTheme(string theme)
    {
        if (_loading || _host.Settings.Theme == theme) return;
        _host.Settings.Theme = theme;
        App.ApplyTheme(theme);
        OnPropertyChanged(nameof(ThemeLight));
        OnPropertyChanged(nameof(ThemeDark));
        OnPropertyChanged(nameof(ThemeSystem));
        Save();
    }

    partial void OnLangAutoChanged(bool value) { if (value) SetLanguage("auto"); }
    partial void OnLangPlChanged(bool value) { if (value) SetLanguage("pl"); }
    partial void OnLangEnChanged(bool value) { if (value) SetLanguage("en"); }

    private void SetLanguage(string lang)
    {
        if (_loading) return;
        _host.Settings.Language = lang;
        Loc.Instance.SetLanguage(lang);
        Save();
    }

    partial void OnIntervalChanged(int value)
    {
        OnPropertyChanged(nameof(Interval500));
        OnPropertyChanged(nameof(Interval1000));
        OnPropertyChanged(nameof(Interval2000));
        OnPropertyChanged(nameof(Interval5000));
        if (_loading) return;
        _host.Settings.StatsIntervalMs = value;
        Save();
        _host.Server?.RefreshStatsInterval();
    }

    private bool _suppressElevated;

    partial void OnElevatedSensorsChanged(bool value)
    {
        if (_loading || _suppressElevated) return;
        _ = ApplyElevatedAsync(value);
    }

    /// <summary>Włączenie pokazuje monit UAC; odmowa lub błąd cofa przełącznik. Wyłączenie zamyka pomocnika.</summary>
    private async Task ApplyElevatedAsync(bool enable)
    {
        if (!enable)
        {
            _host.Settings.ElevatedSensors = false;
            _host.AdaptiveSensors.Disable();
            Save();
            RefreshElevatedStatus();
            return;
        }
        _host.Settings.ElevatedSensors = true;
        var state = await _host.AdaptiveSensors.EnableAsync();
        if (state != HelperState.Active)
        {
            _host.Settings.ElevatedSensors = false;
            _suppressElevated = true;
            ElevatedSensors = false;
            _suppressElevated = false;
        }
        Save();
        RefreshElevatedStatus();
    }

    private void RefreshElevatedStatus()
    {
        var loc = Loc.Instance;
        var state = _host.AdaptiveSensors.State;
        ElevatedStatus = state switch
        {
            HelperState.Active => loc["set.elevated.active"],
            HelperState.Starting => loc["set.elevated.starting"],
            HelperState.Declined => loc["set.elevated.declined"],
            HelperState.Failed => loc["set.elevated.failed"],
            _ => ElevatedSensors ? loc["set.elevated.pending"] : loc["set.elevated.off"],
        };
    }
    private void Save()
    {
        _host.SaveSettings();
        Message = Loc.Instance["set.saved"];
    }

    [RelayCommand]
    private async Task ApplyNetwork()
    {
        if (!int.TryParse(PortText, out var port) || port is < 1024 or > 65535)
        {
            Message = Loc.Instance["set.porterror"];
            return;
        }
        _host.Settings.Port = port;
        _host.Settings.ComputerName = string.IsNullOrWhiteSpace(ComputerName) ? Environment.MachineName : ComputerName.Trim();
        _host.Settings.DiscoveryEnabled = Discovery;
        _host.SaveSettings();
        await _host.RestartServerAsync();
        Message = _host.ServerError is { } e ? e : Loc.Instance["set.saved"];
    }

    [RelayCommand]
    private async Task AddFirewallRules()
    {
        var port = _host.Server?.BoundPort ?? _host.Settings.Port;
        var result = await Task.Run(() => FirewallService.Apply(port, ProtocolConstants.DiscoveryPort));
        Message = result switch
        {
            FirewallResult.Cancelled => Loc.Instance["set.firewall.cancelled"],
            FirewallResult.Failed => Loc.Instance["set.firewall.failed"],
            _ => Loc.Instance["set.saved"],
        };
        _host.Log.Add(Core.Logging.LogCategory.System, $"Reguły zapory: {result}.");
        RefreshFirewall();
    }

    private void RefreshFirewall()
    {
        _ = Task.Run(() =>
        {
            var present = FirewallService.IsRulePresent();
            Ui.Post(() =>
            {
                FirewallOk = present;
                FirewallStatus = Loc.Instance[present ? "set.firewall.present" : "set.firewall.missing"];
            });
        });
    }
}
