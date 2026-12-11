using System.ComponentModel;
using System.Diagnostics;
using System.Security.Principal;
using HandDeck.Core.Logging;
using HandDeck.Core.Protocol;
using HandDeck.Core.Services;

namespace HandDeck.Platform;

public enum HelperState
{
    /// <summary>Opcja wyłączona albo pomocnik jeszcze nieuruchamiany (czujniki bez uprawnień administratora).</summary>
    Inactive,
    Starting,
    Active,
    /// <summary>Użytkownik odrzucił monit UAC.</summary>
    Declined,
    Failed,
}

/// <summary>
/// Czujniki z opcjonalnym pomocnikiem z uprawnieniami administratora. Zawsze działa zwykły odczyt bez uprawnień
/// (dane są od razu); jeśli opcja jest włączona i pomocnik się uruchomi (zgoda UAC), przejmuje on odczyty i dostarcza
/// dodatkowe sensory (temperatura, taktowanie, moc CPU). Gdy zgody brak lub pomocnik padnie – wracamy do odczytu bez uprawnień.
/// </summary>
public sealed class AdaptiveSensorService : ISensorService
{
    private readonly ISensorService _fallback;
    private readonly Func<bool> _elevatedEnabled;
    private readonly ActivityLog? _log;
    private readonly object _lock = new();
    private SensorHelperClient? _client;
    private Process? _helperProcess;
    private StatsSnapshot? _clientLatest;
    private bool _running;
    private int _interval = 1000;
    private bool _connecting;
    private bool _declinedThisSession;

    public AdaptiveSensorService(ISensorService fallback, Func<bool> elevatedEnabled, ActivityLog? log = null)
    {
        _fallback = fallback;
        _elevatedEnabled = elevatedEnabled;
        _log = log;
        _fallback.Updated += s => { if (!HelperActive) Updated?.Invoke(s); };
    }

    public HelperState State { get; private set; } = HelperState.Inactive;

    public event Action? StateChanged;
    public event Action<StatsSnapshot>? Updated;

    private bool HelperActive
    {
        get { lock (_lock) return _client is not null; }
    }

    public StatsSnapshot? Latest
    {
        get { lock (_lock) return _client is not null ? _clientLatest : _fallback.Latest; }
    }

    public void Start(int intervalMs)
    {
        bool launch;
        lock (_lock)
        {
            _running = true;
            _interval = intervalMs;
            if (_client is not null) { _client.Start(intervalMs); return; }
            launch = _elevatedEnabled() && !_connecting && !_declinedThisSession;
        }
        _fallback.Start(intervalMs);
        if (launch) _ = Task.Run(() => ConnectHelperAsync());
    }

    public void Stop()
    {
        lock (_lock)
        {
            _running = false;
            _clientLatest = null;
            _client?.Stop();
        }
        _fallback.Stop();
    }

    /// <summary>Wywoływane po jawnym włączeniu opcji w Ustawieniach: pokazuje monit UAC i czeka na wynik.</summary>
    public async Task<HelperState> EnableAsync()
    {
        lock (_lock) _declinedThisSession = false;
        if (HelperActive) return HelperState.Active;
        await ConnectHelperAsync();
        return State;
    }

    /// <summary>Wyłączenie opcji: zamyka pomocnika (proces z uprawnieniami nie zostaje w tle).</summary>
    public void Disable()
    {
        SensorHelperClient? client;
        lock (_lock)
        {
            client = _client;
            _client = null;
            _clientLatest = null;
            _declinedThisSession = false;
        }
        ShutdownHelper(client);
        SetState(HelperState.Inactive);
        lock (_lock) { if (_running) _fallback.Start(_interval); }
    }

    private async Task ConnectHelperAsync()
    {
        lock (_lock)
        {
            if (_connecting || _client is not null) return;
            _connecting = true;
        }
        SetState(HelperState.Starting);
        Process? process = null;
        try
        {
            var sid = WindowsIdentity.GetCurrent().User!.Value;
            var pipe = SensorHelperServer.PipePrefix + Guid.NewGuid().ToString("N");
            var exe = Environment.ProcessPath ?? throw new InvalidOperationException("Nieznana ścieżka pliku wykonywalnego.");
            try
            {
                process = Process.Start(new ProcessStartInfo(exe,
                    $"{SensorHelperServer.HelperArg} --pipe {pipe} --parent {Environment.ProcessId} --sid {sid}")
                {
                    Verb = "runas", // standardowy monit UAC
                    UseShellExecute = true,
                    WindowStyle = ProcessWindowStyle.Hidden,
                });
            }
            catch (Win32Exception ex) when (ex.NativeErrorCode == 1223) // anulowano UAC
            {
                lock (_lock) _declinedThisSession = true;
                _log?.Add(LogCategory.System, "Rozszerzone czujniki: użytkownik odrzucił monit o uprawnienia (UAC).");
                SetState(HelperState.Declined);
                return;
            }
            if (process is null) { SetState(HelperState.Failed); return; }

            int? pid = null;
            try { pid = process.Id; } catch (Exception ex) when (ex is InvalidOperationException or Win32Exception) { }
            var client = await SensorHelperClient.ConnectAsync(pipe, pid, TimeSpan.FromSeconds(30), CancellationToken.None, exe);
            if (client is null)
            {
                _log?.Add(LogCategory.Error, "Rozszerzone czujniki: nie udało się połączyć z pomocnikiem.");
                try { process.Kill(); } catch { }
                SetState(HelperState.Failed);
                return;
            }

            client.Updated += s =>
            {
                lock (_lock) _clientLatest = s;
                Updated?.Invoke(s);
            };
            client.Disconnected += () => OnHelperLost(client);
            lock (_lock)
            {
                _client = client;
                _helperProcess = process;
                process = null; // własność przejęta
                if (_running)
                {
                    _fallback.Stop();
                    client.Start(_interval);
                }
            }
            _log?.Add(LogCategory.System, "Rozszerzone czujniki: pomocnik z uprawnieniami administratora jest aktywny.");
            SetState(HelperState.Active);
        }
        catch (Exception ex)
        {
            _log?.Add(LogCategory.Error, $"Rozszerzone czujniki: {ex.Message}");
            SetState(HelperState.Failed);
        }
        finally
        {
            process?.Dispose();
            lock (_lock) _connecting = false;
        }
    }

    private void OnHelperLost(SensorHelperClient lost)
    {
        lock (_lock)
        {
            if (!ReferenceEquals(_client, lost)) return; // zamknięty celowo
            _client = null;
            _clientLatest = null;
            if (_running) _fallback.Start(_interval);
        }
        _log?.Add(LogCategory.Error, "Rozszerzone czujniki: pomocnik zakończył pracę – wracam do odczytu bez uprawnień administratora.");
        SetState(HelperState.Failed);
    }

    private void ShutdownHelper(SensorHelperClient? client)
    {
        try { client?.Quit(); } catch { }
        client?.Dispose();
        Process? p;
        lock (_lock) { p = _helperProcess; _helperProcess = null; }
        if (p is null) return;
        try
        {
            if (!p.WaitForExit(2000)) p.Kill(); // Kill procesu podniesionego może się nie powieść – i tak zakończy się z rodzicem
        }
        catch { }
        p.Dispose();
    }

    private void SetState(HelperState state)
    {
        State = state;
        StateChanged?.Invoke();
    }

    public void Dispose()
    {
        SensorHelperClient? c;
        lock (_lock) { c = _client; _client = null; }
        ShutdownHelper(c);
        _fallback.Dispose();
    }
}
