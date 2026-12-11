using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using HandDeck.Core.Logging;
using HandDeck.Core.Protocol;
using HandDeck.Core.Security;
using HandDeck.Core.Services;
using HandDeck.Server;

namespace HandDeck.TestSupport;

public sealed class FakeVolume : IVolumeService
{
    public VolumeState State { get; private set; } = new(30, false, true, "Test");
    public event Action<VolumeState>? Changed;
    public VolumeState Get() => State;
    public bool Set(int? level, bool? muted)
    {
        State = State with { Level = level ?? State.Level, Muted = muted ?? State.Muted };
        Changed?.Invoke(State);
        return true;
    }
    public void Dispose() { }
}

public sealed class FakeMedia : IMediaService
{
    public List<string> Commands { get; } = [];
    public MediaState State { get; set; } = MediaState.None with { HasSession = true, Title = "Utwór", Artist = "Artysta", PlaybackStatus = "playing", CanPlayPause = true };
    public event Action<MediaState>? Changed;
    public MediaState Get() => State;
    public Task<bool> CommandAsync(string command, long? positionMs)
    {
        Commands.Add(command + (positionMs is { } p ? ":" + p : ""));
        Changed?.Invoke(State);
        return Task.FromResult(true);
    }
    public byte[]? GetThumbnail(string id) => id == "aabbccdd" ? [0x89, 0x50, 0x4E, 0x47, 1, 2, 3] : null;
    public void Dispose() { }
}

public sealed class FakeMixer : IMixerService
{
    public MixerState State { get; private set; } = new(
    [
        new MixerSession("aaaaaaaaaaaaaaaa", "Przeglądarka", 100, 40, false, true, false, "00112233445566778899aabbccddeeff"),
        new MixerSession("bbbbbbbbbbbbbbbb", "System sounds", 0, 100, true, false, true, null),
    ]);
    public int Starts, Stops;
    public bool Running;
    public event Action<MixerState>? Changed;
    public MixerState Get() => State;
    public bool Set(string sessionId, int? level, bool? muted)
    {
        if (State.Sessions.All(s => s.Id != sessionId)) return false;
        State = new MixerState(State.Sessions.Select(s => s.Id != sessionId ? s : s with { Volume = level ?? s.Volume, Muted = muted ?? s.Muted }).ToArray());
        Changed?.Invoke(State);
        return true;
    }
    public byte[]? GetIcon(string iconId) => iconId == "00112233445566778899aabbccddeeff" ? [0x89, 0x50, 0x4E, 0x47, 9, 9] : null;
    public void Start() { Starts++; Running = true; }
    public void Stop() { Stops++; Running = false; }
    public void Dispose() { }
}

public sealed class FakeAudioDevices : IAudioDeviceService
{
    public AudioDevicesState State { get; private set; } = new(
        [new AudioDevice("1111111111111111", "Głośniki", true), new AudioDevice("2222222222222222", "Słuchawki", false)],
        [new AudioDevice("3333333333333333", "Mikrofon USB", true), new AudioDevice("4444444444444444", "Mikrofon wbudowany", false)]);
    public event Action? Changed;
    public AudioDevicesState Get() => State;
    public bool SetDefault(string flow, string deviceId)
    {
        var list = flow == "output" ? State.Output : flow == "input" ? State.Input : null;
        if (list is null || list.All(d => d.Id != deviceId)) return false;
        var updated = list.Select(d => d with { IsDefault = d.Id == deviceId }).ToArray();
        State = flow == "output" ? State with { Output = updated } : State with { Input = updated };
        Changed?.Invoke();
        return true;
    }
    public void Dispose() { }
}

public sealed class RecordingExecutor : HandDeck.Core.Macros.IActionExecutor
{
    public readonly List<string> Executed = [];
    public Task<string?> ExecuteAsync(HandDeck.Core.Macros.MacroAction action, CancellationToken ct)
    {
        lock (Executed) Executed.Add(action.Type);
        return Task.FromResult<string?>(null);
    }
}

public sealed class FakeSensors : ISensorService
{
    public int Starts, Stops;
    public bool Running;
    public StatsSnapshot? Latest { get; private set; }
    public event Action<StatsSnapshot>? Updated;
    public int LastInterval;
    public void Start(int intervalMs) { Starts++; Running = true; LastInterval = intervalMs; Publish(); }
    public void Stop() { Stops++; Running = false; }
    public void Publish()
    {
        Latest = new StatsSnapshot(1, new CpuStats("Test CPU", 12.5, null, null, null, [10, 15]), new RamStats(16, 8, 8, 50), 100,
            [new GpuStats("Test GPU", 33.3, 61, 1800, 900, 2L << 30, 8L << 30, 120, null)],
            [new DiskStats("C:", "System", "Test SSD", 500_000_000_000L, 100_000_000_000L, 2048, 4096, null)],
            [new NetworkStats("Ethernet", "ethernet", 1000, 500, 10_000_000, 5_000_000)],
            new BatteryStats(false, null, null, true, null));
        Updated?.Invoke(Latest);
    }
    public void Dispose() { }
}

/// <summary>Uruchamia prawdziwy serwer Kestrel (HTTPS, port losowy, loopback) z atrapami usług systemowych.</summary>
public sealed class TestHost : IAsyncDisposable
{
    public FakeVolume Volume { get; } = new();
    public FakeMedia Media { get; } = new();
    public FakeMixer Mixer { get; } = new();
    public FakeAudioDevices AudioDevices { get; } = new();
    public RecordingExecutor MacroExecutor { get; } = new();
    public HandDeck.Core.Macros.MacroService Macros { get; }
    public const string LockButtonId = "11111111111111111111111111111111";
    public const string ShutdownButtonId = "22222222222222222222222222222222";
    public const string FolderButtonId = "33333333333333333333333333333333";
    public FakeSensors Sensors { get; } = new();
    public ActivityLog Log { get; } = new();
    public DeviceRegistry Registry { get; } = new(null, new NullSecretProtector());
    public PairingService Pairing { get; }
    public CertificateBundle Cert { get; } = CertificateService.LoadOrCreate(null, new NullSecretProtector(), "TEST");
    public HandDeckServer Server { get; }
    public int Port => Server.BoundPort;

    public TestHost()
    {
        Macros = new HandDeck.Core.Macros.MacroService(new HandDeck.Core.Macros.MacroStore(null, null), MacroExecutor, Log);
        Macros.Library.Profiles.Add(new HandDeck.Core.Macros.MacroProfile
        {
            Id = "99999999999999999999999999999999",
            Name = "Test",
            Buttons =
            [
                new() { Id = LockButtonId, Name = "Blokada", IconKey = "lock", Color = "#19D3C5", Actions = [new() { Type = "lock" }] },
                new() { Id = ShutdownButtonId, Name = "Wylacz", IconKey = "power", Color = "#FF5C6C", RequireConfirmation = true,
                        Actions = [new() { Type = "launch", Path = @"C:\Tajne\program.exe", Args = "--sekret" }, new() { Type = "shutdown" }] },
            ],
            Folders = [new() { Id = "88888888888888888888888888888888", Name = "Folder", Buttons = [new() { Id = FolderButtonId, Name = "Zrzut", IconKey = "screenshot", Actions = [new() { Type = "screenshot" }] }] }],
        });
        Pairing = new PairingService(Registry, Cert.Fingerprint);
        Server = new HandDeckServer(new ServerOptions(0, "test-server-id", "TEST-PC", Cert, () => 500, null, LoopbackOnly: true), Registry, Pairing, Volume, Media, Mixer, AudioDevices, Macros, Sensors, Log);
    }

    public static async Task<TestHost> StartAsync()
    {
        var h = new TestHost();
        await h.Server.StartAsync();
        return h;
    }

    public HttpClient NewClient(string? fingerprint = null)
    {
        var fp = fingerprint ?? Cert.Fingerprint;
        var handler = new SocketsHttpHandler
        {
            SslOptions = { RemoteCertificateValidationCallback = (_, cert, _, _) => cert is not null && CertificateService.Fingerprint(cert) == fp },
        };
        return new HttpClient(handler) { BaseAddress = new Uri($"https://127.0.0.1:{Port}"), Timeout = TimeSpan.FromSeconds(10) };
    }

    /// <summary>Paruje urządzenie jak prawdziwy klient (dowód HMAC) i zwraca token.</summary>
    public async Task<(string token, string deviceId)> PairAsync(string deviceId = "device-12345678")
    {
        var offer = Pairing.Issue();
        using var http = NewClient();
        var nonce = Guid.NewGuid().ToString("N");
        var res = await http.PostAsJsonAsync("/api/v1/pair", new PairRequest(deviceId, "Test phone", nonce,
            PairingService.ComputeProof(offer.Code, Cert.Fingerprint, nonce, deviceId)), Json.Options);
        res.EnsureSuccessStatusCode();
        var body = await res.Content.ReadFromJsonAsync<PairResponse>(Json.Options);
        return (body!.Token, deviceId);
    }

    public static HttpRequestMessage Authed(HttpMethod method, string url, string token, object? body = null, bool replayHeaders = true, string? nonce = null, long? ts = null)
    {
        var req = new HttpRequestMessage(method, url);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (replayHeaders)
        {
            req.Headers.Add(ProtocolConstants.HeaderNonce, nonce ?? Guid.NewGuid().ToString("N"));
            req.Headers.Add(ProtocolConstants.HeaderTimestamp, (ts ?? DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()).ToString());
        }
        if (body is not null) req.Content = JsonContent.Create(body, body.GetType(), options: Json.Options);
        return req;
    }

    public async Task<WsClient> ConnectWsAsync(string token)
    {
        var ws = new ClientWebSocket();
        ws.Options.SetRequestHeader("Authorization", "Bearer " + token);
        ws.Options.RemoteCertificateValidationCallback = (_, cert, _, _) => cert is not null && CertificateService.Fingerprint(cert) == Cert.Fingerprint;
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await ws.ConnectAsync(new Uri($"wss://127.0.0.1:{Port}/ws"), cts.Token);
        return new WsClient(ws);
    }

    public async ValueTask DisposeAsync() => await Server.DisposeAsync();
}

public sealed class WsClient(ClientWebSocket ws) : IAsyncDisposable
{
    public ClientWebSocket Socket => ws;

    public Task SendAsync(object message) =>
        ws.SendAsync(JsonSerializer.SerializeToUtf8Bytes(message, Json.Options), WebSocketMessageType.Text, true, CancellationToken.None);

    public async Task<JsonElement?> ReceiveAsync(int timeoutMs = 5000)
    {
        using var cts = new CancellationTokenSource(timeoutMs);
        var buf = new byte[8192];
        try
        {
            var r = await ws.ReceiveAsync(buf, cts.Token);
            if (r.MessageType == WebSocketMessageType.Close) return null;
            return JsonDocument.Parse(Encoding.UTF8.GetString(buf, 0, r.Count)).RootElement.Clone();
        }
        catch (OperationCanceledException) { return null; }
        catch (WebSocketException) { return null; }
    }

    /// <summary>Czyta wiadomości aż do napotkania danego typu (null = timeout/zamknięcie).</summary>
    public async Task<JsonElement?> WaitForAsync(string type, int timeoutMs = 5000)
    {
        var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        while (DateTime.UtcNow < deadline)
        {
            var m = await ReceiveAsync((int)Math.Max(100, (deadline - DateTime.UtcNow).TotalMilliseconds));
            if (m is null) return null;
            if (m.Value.GetProperty("type").GetString() == type) return m;
        }
        return null;
    }

    public static object Cmd(string action, object? extra = null, string? id = null, long? ts = null)
    {
        var d = new Dictionary<string, object?>
        {
            ["type"] = "cmd",
            ["id"] = id ?? Guid.NewGuid().ToString("N"),
            ["ts"] = ts ?? DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
            ["action"] = action,
        };
        if (extra is not null)
            foreach (var p in JsonSerializer.SerializeToElement(extra, Json.Options).EnumerateObject()) d[p.Name] = p.Value;
        return d;
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            if (ws.State == WebSocketState.Open)
            {
                using var cts = new CancellationTokenSource(2000);
                await ws.CloseAsync(WebSocketCloseStatus.NormalClosure, null, cts.Token);
            }
        }
        catch { }
        ws.Dispose();
    }
}
