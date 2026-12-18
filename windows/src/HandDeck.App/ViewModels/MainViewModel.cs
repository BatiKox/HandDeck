using CommunityToolkit.Mvvm.ComponentModel;
using HandDeck.App.Services;

namespace HandDeck.App.ViewModels;

public enum Tab { Dashboard, Devices, Boards, Macros, Settings, Logs }

public partial class MainViewModel : ObservableObject
{
    private bool _windowVisible;

    public MainViewModel(AppHost host)
    {
        Dashboard = new DashboardViewModel(host);
        Devices = new DevicesViewModel(host);
        Settings = new SettingsViewModel(host);
        Logs = new LogsViewModel(host);
        Macros = new MacrosViewModel(host);
    }

    public string Version => "v" + typeof(MainViewModel).Assembly.GetName().Version?.ToString(3);

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void Pair()
    {
        Selected = Tab.Devices;
        Devices.OpenPairing();
    }

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void ShowLogs() => Selected = Tab.Logs;

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void ShowSettings()
    {
        Selected = Tab.Settings;
        Settings.NetworkExpanded = true;
    }

    public DashboardViewModel Dashboard { get; }
    public DevicesViewModel Devices { get; }
    public SettingsViewModel Settings { get; }
    public LogsViewModel Logs { get; }
    public MacrosViewModel Macros { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDashboard), nameof(IsDevices), nameof(IsBoards), nameof(IsMacros), nameof(IsSettings), nameof(IsLogs))]
    private Tab _selected = Tab.Dashboard;

    public bool IsDashboard { get => Selected == Tab.Dashboard; set { if (value) Selected = Tab.Dashboard; } }
    public bool IsDevices { get => Selected == Tab.Devices; set { if (value) Selected = Tab.Devices; } }
    public bool IsBoards { get => Selected == Tab.Boards; set { if (value) Selected = Tab.Boards; } }
    public bool IsMacros { get => Selected == Tab.Macros; set { if (value) Selected = Tab.Macros; } }
    public bool IsSettings { get => Selected == Tab.Settings; set { if (value) Selected = Tab.Settings; } }
    public bool IsLogs { get => Selected == Tab.Logs; set { if (value) Selected = Tab.Logs; } }

    partial void OnSelectedChanged(Tab value) => ApplyActivity();

    /// <summary>Okno ukryte = zero odpytywania czujników i brak aktywnego kodu parowania.</summary>
    public void SetWindowVisible(bool visible)
    {
        _windowVisible = visible;
        ApplyActivity();
    }

    private void ApplyActivity()
    {
        Dashboard.SetActive(_windowVisible && Selected == Tab.Dashboard);
        Devices.SetActive(_windowVisible && Selected == Tab.Devices);
    }
}
