using System.Collections.ObjectModel;
using System.Net.NetworkInformation;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HandDeck.App.Localization;
using HandDeck.App.Services;
using HandDeck.Core.Network;
using HandDeck.Core.Protocol;
using HandDeck.Server;

namespace HandDeck.App.ViewModels;

public sealed record AddressItem(string Address, string Kind);

public sealed record ClientItem(string Name, string Kind, string Remote, string Latency);

public partial class DashboardViewModel : ObservableObject
{
    private readonly AppHost _host;
    private bool _active;

    public DashboardViewModel(AppHost host)
    {
        _host = host;
        host.ServerStateChanged += () => Ui.Post(Refresh);
        host.UiSensors.Updated += s => Ui.Post(() => ApplyStats(s));
        NetworkChange.NetworkAddressChanged += (_, _) => Ui.Post(RefreshAddresses);
        Loc.Instance.PropertyChanged += (_, _) => Refresh();
        Refresh();
        RefreshAddresses();
    }

    public ObservableCollection<AddressItem> Addresses { get; } = [];
    public ObservableCollection<ClientItem> Clients { get; } = [];

    [ObservableProperty] private string _statusText = "";
    [ObservableProperty] private bool _isRunning;
    [ObservableProperty] private int _port;
    [ObservableProperty] private string _cpuName = "";
    [ObservableProperty] private string _cpuUsage = "";
    [ObservableProperty] private string _cpuTemp = "";
    [ObservableProperty] private string _ramText = "";
    [ObservableProperty] private string _uptimeText = "";
    [ObservableProperty] private string _gpuName = "";
    [ObservableProperty] private string _gpuUsage = "";
    [ObservableProperty] private string _gpuTemp = "";
    [ObservableProperty] private string _gpuVram = "";
    [ObservableProperty] private string _disksText = "";
    [ObservableProperty] private string _networkText = "";
    [ObservableProperty] private string _batteryText = "";
    [ObservableProperty] private bool _hasClients;
    [ObservableProperty] private bool _noClients = true;
    [ObservableProperty] private bool _noAddresses;

    /// <summary>Statystyki lokalne są odpytywane tylko, gdy okno jest widoczne na tej karcie.</summary>
    public void SetActive(bool active)
    {
        if (active == _active) return;
        _active = active;
        if (active)
        {
            ApplyStatsNone();
            _host.UiSensors.Start(Math.Max(1000, _host.Settings.StatsIntervalMs));
        }
        else _host.UiSensors.Stop();
    }

    private void Refresh()
    {
        var loc = Loc.Instance;
        var server = _host.Server;
        IsRunning = server is { IsRunning: true };
        Port = IsRunning ? server!.BoundPort : _host.Settings.Port;
        StatusText = IsRunning ? loc["dash.running"]
            : _host.ServerError is { } err ? loc.Format("dash.error", err) : loc["dash.stopped"];

        Clients.Clear();
        foreach (var c in server?.Clients ?? [])
            Clients.Add(new ClientItem(c.DeviceName, KindLabel(c.Transport), c.RemoteAddress,
                c.LatencyMs is { } l ? loc.Format("dash.latency", l) : "–"));
        HasClients = Clients.Count > 0;
        NoClients = !HasClients;
        RefreshAddresses();
        if (!_active) ApplyStatsNone();
    }

    private void RefreshAddresses()
    {
        Addresses.Clear();
        foreach (var e in NetworkInfo.GetEndpoints())
            Addresses.Add(new AddressItem(e.Address.ToString(), KindLabel(e.Kind)));
        NoAddresses = Addresses.Count == 0;
    }

    public static string KindLabel(ConnectionKind kind) => Loc.Instance[kind switch
    {
        ConnectionKind.Wifi => "kind.wifi",
        ConnectionKind.Ethernet => "kind.ethernet",
        ConnectionKind.UsbTether => "kind.usb",
        _ => "kind.other",
    }];

    [ObservableProperty] private string _ramUsage = "—";
    [ObservableProperty] private double[] _cpuHistory = [];
    [ObservableProperty] private double[] _gpuHistory = [];
    [ObservableProperty] private double[] _ramHistory = [];

    private static double[] Sample(double[] history, double? value) =>
        value is { } n && double.IsFinite(n) ? [.. history.TakeLast(59), Math.Clamp(n, 0, 100)] : [];

    private void ApplyStatsNone()
    {
        var na = Loc.Instance["dash.unavailable"];
        CpuName = "";
        CpuUsage = RamUsage = "—";
        CpuHistory = GpuHistory = RamHistory = [];
        CpuTemp = na;
        RamText = na;
        UptimeText = TimeSpan.FromSeconds(Environment.TickCount64 / 1000).ToString(@"d\.hh\:mm\:ss");
        GpuName = "";
        GpuUsage = "—";
        GpuTemp = na;
        GpuVram = na;
        DisksText = na;
        NetworkText = na;
        BatteryText = na;
    }

    private void ApplyStats(StatsSnapshot s)
    {
        if (!_active) return;
        var na = Loc.Instance["dash.unavailable"];
        CpuHistory = Sample(CpuHistory, s.Cpu.UsagePercent);
        GpuHistory = Sample(GpuHistory, s.Gpus?.FirstOrDefault()?.UsagePercent);
        RamHistory = Sample(RamHistory, s.Ram?.UsagePercent);
        RamUsage = s.Ram?.UsagePercent is { } ram ? $"{ram:0.#}%" : "—";
        CpuName = s.Cpu.Name ?? "";
        CpuUsage = s.Cpu.UsagePercent is { } u ? $"{u:0.#}%" : "—";
        CpuTemp = s.Cpu.TemperatureC is { } t ? $"{t:0.#} °C" : na;
        RamText = s.Ram is { TotalBytes: { } total, UsedBytes: { } used }
            ? $"{used / 1073741824.0:0.0} / {total / 1073741824.0:0.0} GB"
            : na;
        UptimeText = TimeSpan.FromSeconds(s.UptimeSeconds).ToString(@"d\.hh\:mm\:ss");
        if (s.Gpus is { Length: > 0 } gpus)
        {
            var g = gpus[0];
            GpuName = g.Name;
            GpuUsage = g.UsagePercent is { } gu ? $"{gu:0.#}%" : "—";
            GpuTemp = g.TemperatureC is { } gt ? $"{gt:0.#} °C" : na;
            GpuVram = g is { VramUsedBytes: { } vu, VramTotalBytes: { } vt } ? $"{vu / 1073741824.0:0.0} / {vt / 1073741824.0:0.0} GB" : na;
        }
        else
        {
            GpuName = "";
            GpuUsage = "—";
            GpuTemp = GpuVram = na;
        }
        DisksText = s.Disks is { Length: > 0 } disks
            ? string.Join("\n", disks.Select(d =>
                $"{d.Name} {d.Label}".Trim() + "  –  " +
                (d is { TotalBytes: { } dt, FreeBytes: { } df } ? $"{Fmt.Bytes(df)} / {Fmt.Bytes(dt)}" : na) +
                "   ↓ " + (d.ReadBytesPerSec is { } dr ? Fmt.Rate(dr) : na) + "  ↑ " + (d.WriteBytesPerSec is { } dw ? Fmt.Rate(dw) : na) +
                (d.TemperatureC is { } tc ? $"   {tc:0} °C" : "")))
            : na;
        NetworkText = s.Network is { Length: > 0 } nets
            ? $"{nets[0].Name}:  ↓ {(nets[0].DownBytesPerSec is { } nd ? Fmt.Rate(nd) : na)}   ↑ {(nets[0].UpBytesPerSec is { } nu ? Fmt.Rate(nu) : na)}   " +
              $"({(nets[0].TotalReceivedBytes is { } tr ? Fmt.Bytes(tr) : na)} / {(nets[0].TotalSentBytes is { } ts ? Fmt.Bytes(ts) : na)})"
            : na;
        BatteryText = s.Battery switch
        {
            null => na,
            { HasBattery: false } => Loc.Instance["dash.nobattery"],
            var b => $"{(b.Percent is { } bp ? bp + "%" : na)}  –  " +
                     (b.IsCharging == true ? Loc.Instance["dash.charging"] : b.IsPluggedIn == true ? Loc.Instance["dash.plugged"] : Loc.Instance["dash.onbattery"]) +
                     (b.RemainingMinutes is { } bm ? $"  ({Fmt.Minutes(bm)})" : ""),
        };
    }

    [RelayCommand]
    private Task RestartServer() => _host.RestartServerAsync();
}
