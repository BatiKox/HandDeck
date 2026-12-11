using System.IO;
using HandDeck.Core.Config;
using HandDeck.Core.Logging;
using HandDeck.Core.Macros;
using HandDeck.Core.Security;
using HandDeck.Core.Services;
using HandDeck.Platform;
using HandDeck.Server;

namespace HandDeck.App.Services;

/// <summary>Korzeń kompozycji: tworzy usługi, uruchamia i restartuje serwer. Brak logiki UI.</summary>
public sealed class AppHost : IAsyncDisposable
{
    private readonly SettingsStore _settingsStore;
    private readonly SemaphoreSlim _serverLock = new(1, 1);
    private readonly SensorHub _sensorHub;
    private ISensorService? _serverLease;

    public AppHost()
    {
        DataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HandDeck");
        Directory.CreateDirectory(DataDir);
        Log = new ActivityLog(Path.Combine(DataDir, "logs"));
        _settingsStore = new SettingsStore(Path.Combine(DataDir, "settings.json"));
        Settings = _settingsStore.Load();
        _settingsStore.Save(Settings); // utrwala m.in. ServerId

        var protector = new DpapiProtector();
        Registry = new DeviceRegistry(Path.Combine(DataDir, "devices.bin"), protector);
        Certificate = CertificateService.LoadOrCreate(Path.Combine(DataDir, "server-cert.bin"), protector, Environment.MachineName);
        Pairing = new PairingService(Registry, Certificate.Fingerprint);

        Volume = new CoreAudioVolumeService(Log);
        Media = new SmtcMediaService(Log);
        Mixer = new AudioMixerService(Log);
        AudioDevices = new AudioDeviceService(Log);
        Focus = new ForegroundFocusService(Log);
        Macros = new MacroService(new MacroStore(Path.Combine(DataDir, "macros.json"), Path.Combine(DataDir, "macro-icons")), new WindowsActionExecutor(), Log, () => Settings.MacrosEnabled);
        AdaptiveSensors = new AdaptiveSensorService(new HardwareSensorService(Log), () => Settings.ElevatedSensors, Log);
        _sensorHub = new SensorHub(AdaptiveSensors);
        UiSensors = _sensorHub.CreateLease();
    }

    /// <summary>Czujniki z opcjonalnym pomocnikiem z uprawnieniami administratora (opcja w Ustawieniach).</summary>
    public AdaptiveSensorService AdaptiveSensors { get; }
    public string DataDir { get; }
    public ActivityLog Log { get; }
    public AppSettings Settings { get; }
    public DeviceRegistry Registry { get; }
    public CertificateBundle Certificate { get; }
    public PairingService Pairing { get; }
    public IVolumeService Volume { get; }
    public IMediaService Media { get; }
    public IMixerService Mixer { get; }
    public IAudioDeviceService AudioDevices { get; }
    public IFocusService Focus { get; }
    /// <summary>Makra: biblioteka (edytowana w zakładce Makra), katalog dla telefonów i bezpieczne uruchamianie.</summary>
    public MacroService Macros { get; }
    /// <summary>Dzierżawa czujników dla okna Dashboard (działa tylko, gdy okno jest widoczne).</summary>
    public ISensorService UiSensors { get; }
    public HandDeckServer? Server { get; private set; }
    public string? ServerError { get; private set; }

    public event Action? ServerStateChanged;

    public void SaveSettings() => _settingsStore.Save(Settings);

    public async Task StartServerAsync()
    {
        await _serverLock.WaitAsync();
        try
        {
            if (Server is { IsRunning: true }) return;
            _serverLease?.Dispose();
            _serverLease = _sensorHub.CreateLease();
            var server = new HandDeckServer(
                new ServerOptions(Settings.Port, Settings.ServerId, Settings.ComputerName, Certificate, () => Settings.StatsIntervalMs,
                    Settings.DiscoveryEnabled ? HandDeck.Core.Protocol.ProtocolConstants.DiscoveryPort : null),
                Registry, Pairing, Volume, Media, Mixer, AudioDevices, Macros, _serverLease, Log, Focus);
            server.ClientsChanged += () => ServerStateChanged?.Invoke();
            try
            {
                await server.StartAsync();
                Server = server;
                ServerError = null;
            }
            catch (Exception ex)
            {
                Server = null;
                ServerError = ex.Message;
            }
        }
        finally
        {
            _serverLock.Release();
            ServerStateChanged?.Invoke();
        }
    }

    public async Task StopServerAsync()
    {
        await _serverLock.WaitAsync();
        try
        {
            if (Server is { } s)
            {
                Server = null;
                await s.DisposeAsync();
            }
            _serverLease?.Dispose();
            _serverLease = null;
        }
        finally
        {
            _serverLock.Release();
            ServerStateChanged?.Invoke();
        }
    }

    public async Task RestartServerAsync()
    {
        await StopServerAsync();
        await StartServerAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await StopServerAsync();
        Pairing.Cancel();
        Volume.Dispose();
        Media.Dispose();
        Mixer.Dispose();
        AudioDevices.Dispose();
        Macros.Dispose();
        UiSensors.Dispose();
        _sensorHub.Dispose();
    }
}
