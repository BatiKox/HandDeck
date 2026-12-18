using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HandDeck.App.Localization;
using HandDeck.App.Services;
using HandDeck.Core.Network;
using HandDeck.Core.Protocol;
using HandDeck.Core.Security;
using QRCoder;

namespace HandDeck.App.ViewModels;

public partial class DeviceItemViewModel : ObservableObject
{
    private readonly DeviceRegistry _registry;
    private readonly string _id;
    private bool _loading = true;

    public DeviceItemViewModel(DeviceRegistry registry, PairedDevice device, string? onlineInfo)
    {
        _registry = registry;
        _id = device.Id;
        Name = device.Name;
        Online = onlineInfo is not null;
        LastSeen = onlineInfo is not null ? Loc.Instance.Format("dev.online", onlineInfo)
            : Loc.Instance.Format("dev.lastseen", device.LastSeen?.LocalDateTime.ToString("g") ?? Loc.Instance["dev.never"]);
        _volume = device.Permissions.Contains(Permissions.Volume);
        _media = device.Permissions.Contains(Permissions.Media);
        _monitor = device.Permissions.Contains(Permissions.Monitor);
        _audioDevices = device.Permissions.Contains(Permissions.AudioDevices);
        _macros = device.Permissions.Contains(Permissions.Macros);
        _loading = false;
    }

    public string Id => _id;
    public string Name { get; }
    public bool Online { get; }
    public string LastSeen { get; }

    [ObservableProperty] private bool _volume;
    [ObservableProperty] private bool _media;
    [ObservableProperty] private bool _monitor;
    [ObservableProperty] private bool _audioDevices;
    [ObservableProperty] private bool _macros;

    partial void OnVolumeChanged(bool value) => Save();
    partial void OnMediaChanged(bool value) => Save();
    partial void OnMonitorChanged(bool value) => Save();
    partial void OnAudioDevicesChanged(bool value) => Save();
    partial void OnMacrosChanged(bool value) => Save();

    private void Save()
    {
        if (_loading) return;
        var list = new List<string>();
        if (Volume) list.Add(Permissions.Volume);
        if (Media) list.Add(Permissions.Media);
        if (Monitor) list.Add(Permissions.Monitor);
        if (AudioDevices) list.Add(Permissions.AudioDevices);
        if (Macros) list.Add(Permissions.Macros);
        DevicesViewModel.SuppressRefresh = true; // lista nie jest przebudowywana w trakcie klikania pola wyboru
        try { _registry.SetPermissions(_id, list); }
        finally { DevicesViewModel.SuppressRefresh = false; }
    }
}

public partial class DevicesViewModel : ObservableObject
{
    internal static bool SuppressRefresh;

    private readonly AppHost _host;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
    private bool _active;
    [ObservableProperty] private bool _pairingVisible;
    private bool _refreshing;

    public DevicesViewModel(AppHost host)
    {
        _host = host;
        _timer.Tick += (_, _) => Tick();
        host.Registry.Changed += () => Ui.Post(RefreshDevices);
        host.ServerStateChanged += () => Ui.Post(RefreshDevices);
        host.Pairing.OfferChanged += () => Ui.Post(UpdateOffer);
        Loc.Instance.PropertyChanged += (_, _) => RefreshDevices();
        RefreshDevices();
    }

    public ObservableCollection<DeviceItemViewModel> Devices { get; } = [];

    [ObservableProperty] private BitmapSource? _qrImage;
    [ObservableProperty] private string _codeText = "";
    [ObservableProperty] private string _countdownText = "";
    [ObservableProperty] private string _addressesText = "";
    [ObservableProperty] private bool _hasOffer;
    [ObservableProperty] private bool _hasDevices;
    [ObservableProperty] private bool _noDevices = true;

    /// <summary>Kod parowania jest widoczny i ważny wyłącznie, gdy zakładka Urządzenia jest aktywna.</summary>
    public void SetActive(bool active)
    {
        if (active == _active) return;
        _active = active;
        if (!active) ClosePairing();
    }

    [RelayCommand]
    public void OpenPairing()
    {
        if (!_active || PairingVisible) return;
        PairingVisible = true;
        _timer.Start();
        NewCode();
    }

    [RelayCommand]
    private void ClosePairing()
    {
        PairingVisible = false;
        _timer.Stop();
        _host.Pairing.Cancel();
        UpdateOffer();
    }

    [RelayCommand]
    private void NewCode()
    {
        if (!_active || !PairingVisible) return;
        if (_host.Server is not { IsRunning: true }) { UpdateOffer(); return; }
        _host.Pairing.Issue();
    }

    [RelayCommand]
    private void Revoke(DeviceItemViewModel? item)
    {
        if (item is null) return;
        var ok = MessageBox.Show(Loc.Instance.Format("dev.revoke.confirm", item.Name), "HandDeck", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (ok != MessageBoxResult.Yes) return;
        _host.Registry.Revoke(item.Id);
        _host.Log.Add(Core.Logging.LogCategory.Security, $"Usunięto urządzenie \"{item.Name}\" (unieważniono token).");
    }

    private void Tick()
    {
        if (_host.Pairing.Current is { } o)
        {
            var left = (int)Math.Max(0, (o.ExpiresAt - DateTimeOffset.UtcNow).TotalSeconds);
            CountdownText = Loc.Instance.Format("dev.expires", left);
        }
        else if (HasOffer)
        {
            UpdateOffer(); // kod wygasł lub został zużyty (np. po sparowaniu)
        }
    }

    private void UpdateOffer()
    {
        var offer = _host.Pairing.Current;
        var server = _host.Server;
        if (offer is null || server is not { IsRunning: true })
        {
            HasOffer = false;
            QrImage = null;
            CodeText = "";
            CountdownText = Loc.Instance["dev.expired"];
            AddressesText = "";
            return;
        }
        var endpoints = NetworkInfo.GetEndpoints();
        var uri = PairingUri.Build(_host.Settings.ServerId, _host.Settings.ComputerName, endpoints.Select(e => e.Address),
            server.BoundPort, _host.Certificate.Fingerprint, offer.Code);
        QrImage = RenderQr(uri);
        CodeText = offer.Code;
        AddressesText = string.Join("\n", endpoints.Select(e => $"{e.Address}:{server.BoundPort}  ({DashboardViewModel.KindLabel(e.Kind)})"));
        HasOffer = true;
        CountdownText = Loc.Instance.Format("dev.expires", (int)Math.Max(0, (offer.ExpiresAt - DateTimeOffset.UtcNow).TotalSeconds));
    }

    private static BitmapSource RenderQr(string content)
    {
        using var gen = new QRCodeGenerator();
        using var data = gen.CreateQrCode(content, QRCodeGenerator.ECCLevel.M);
        var png = new PngByteQRCode(data).GetGraphic(8, [0, 0, 0, 255], [255, 255, 255, 255], true);
        var bmp = new BitmapImage();
        bmp.BeginInit();
        bmp.CacheOption = BitmapCacheOption.OnLoad;
        bmp.StreamSource = new MemoryStream(png);
        bmp.EndInit();
        bmp.Freeze();
        return bmp;
    }

    private void RefreshDevices()
    {
        if (_refreshing || SuppressRefresh) return;
        _refreshing = true;
        try
        {
            var online = _host.Server?.Clients.ToDictionary(c => c.DeviceId, c => DashboardViewModel.KindLabel(c.Transport) +
                (c.LatencyMs is { } ms ? " · " + Loc.Instance.Format("dash.latency", ms) : "")) ?? [];
            Devices.Clear();
            foreach (var d in _host.Registry.List())
                Devices.Add(new DeviceItemViewModel(_host.Registry, d, online.GetValueOrDefault(d.Id)));
            HasDevices = Devices.Count > 0;
            NoDevices = !HasDevices;
        }
        finally { _refreshing = false; }
    }
}
