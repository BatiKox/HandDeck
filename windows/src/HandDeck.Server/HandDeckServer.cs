using System.Collections.Concurrent;
using System.Net;
using System.Security.Authentication;
using System.Text.Json;
using HandDeck.Core.Logging;
using HandDeck.Core.Macros;
using HandDeck.Core.Network;
using HandDeck.Core.Protocol;
using HandDeck.Core.Security;
using HandDeck.Core.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace HandDeck.Server;

public sealed record ServerOptions(
    int Port,
    string ServerId,
    string ComputerName,
    CertificateBundle Certificate,
    Func<int> StatsIntervalMs,
    /// <summary>Port UDP wykrywania; null wyłącza odpowiadanie na wykrywanie.</summary>
    int? DiscoveryPort = ProtocolConstants.DiscoveryPort,
    /// <summary>Nasłuch tylko na loopback (testy – brak monitu zapory Windows).</summary>
    bool LoopbackOnly = false);

public sealed record ClientView(string DeviceId, string DeviceName, string RemoteAddress, ConnectionKind Transport, DateTimeOffset ConnectedAt, int? LatencyMs);

/// <summary>Lokalny serwer HTTPS/WSS HandDeck (REST + WebSocket). Wielokrotnego użytku: Start/Stop.</summary>
public sealed class HandDeckServer : IAsyncDisposable
{
    private readonly ServerOptions _opt;
    private readonly DeviceRegistry _registry;
    private readonly PairingService _pairing;
    private readonly IVolumeService _volume;
    private readonly IMediaService _media;
    private readonly IMixerService _mixer;
    private readonly IAudioDeviceService _devices;
    private readonly IMacroService _macros;
    private readonly ISensorService _sensors;
    private readonly IFocusService _focus;
    private readonly ActivityLog _log;
    private readonly RateLimiter _limiter;
    private readonly ReplayGuard _replay;
    private readonly ConcurrentDictionary<Guid, ClientSession> _sessions = new();
    private readonly object _stateLock = new();
    private WebApplication? _app;
    private DiscoveryResponder? _discovery;
    private bool _sensorsRunning;
    private bool _mixerRunning;
    private bool _focusRunning;
    private int _runningInterval;

    public HandDeckServer(ServerOptions options, DeviceRegistry registry, PairingService pairing, IVolumeService volume,
        IMediaService media, IMixerService mixer, IAudioDeviceService audioDevices, IMacroService macros, ISensorService sensors, ActivityLog log,
        IFocusService? focus = null, TimeProvider? time = null)
    {
        _opt = options;
        _registry = registry;
        _pairing = pairing;
        _volume = volume;
        _media = media;
        _mixer = mixer;
        _devices = audioDevices;
        _macros = macros;
        _sensors = sensors;
        _focus = focus ?? new NullFocusService();
        _log = log;
        _limiter = new RateLimiter(time);
        _replay = new ReplayGuard(time);
    }

    /// <summary>Atrapa fokusa (testy bez HWND).</summary>
    private sealed class NullFocusService : IFocusService
    {
        public FocusState Get() => FocusState.None;
        public void Start() { }
        public void Stop() { }
#pragma warning disable CS0067
        public event Action<FocusState>? Changed;
#pragma warning restore CS0067
        public void Dispose() { }
    }

    public LayoutExchange Layouts { get; } = new();
    public bool IsRunning => _app is not null;
    public int BoundPort { get; private set; }
    public string? LastError { get; private set; }

    public event Action? ClientsChanged;

    public IReadOnlyList<ClientView> Clients =>
        _sessions.Values.Select(s => s.ToView()).OrderBy(c => c.ConnectedAt).ToList();

    public async Task StartAsync()
    {
        if (_app is not null) return;
        try
        {
            var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions
            {
                ContentRootPath = AppContext.BaseDirectory,
                ApplicationName = "HandDeck",
                EnvironmentName = "Production",
            });
            builder.Logging.ClearProviders();
            builder.Logging.SetMinimumLevel(LogLevel.Debug);
            builder.Logging.AddFilter((category, level) => category?.StartsWith("Microsoft.AspNetCore.Server.Kestrel", StringComparison.Ordinal) == true && level >= LogLevel.Debug);
            builder.Logging.AddProvider(new KestrelLogBridge(_log));
            builder.WebHost.ConfigureKestrel(k =>
            {
                k.AddServerHeader = false;
                k.Limits.MaxRequestBodySize = 8192;
                k.Limits.MaxConcurrentConnections = 64;
                void Configure(ListenOptions lo)
                {
                    lo.Protocols = HttpProtocols.Http1;
                    lo.UseHttps(https =>
                    {
                        https.ServerCertificate = _opt.Certificate.Certificate;
                        https.SslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13;
                    });
                }
                if (_opt.LoopbackOnly) k.Listen(IPAddress.Loopback, _opt.Port, Configure);
                else k.ListenAnyIP(_opt.Port, Configure);
            });

            var app = builder.Build();
            app.UseWebSockets(new WebSocketOptions { KeepAliveInterval = TimeSpan.FromSeconds(20) });
            MapEndpoints(app);
            await app.StartAsync();

            var addr = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
            BoundPort = new Uri(addr.Replace("[::]", "localhost").Replace("0.0.0.0", "localhost")).Port;
            _app = app;
            LastError = null;

            _volume.Changed += OnVolumeChanged;
            _media.Changed += OnMediaChanged;
            _mixer.Changed += OnMixerChanged;
            _devices.Changed += OnDevicesChanged;
            _macros.Changed += OnMacrosChanged;
            _focus.Changed += OnFocusChanged;
            _sensors.Updated += OnStats;
            _registry.Revoked += OnRevoked;
            _registry.Changed += OnRegistryChanged;

            if (_opt.DiscoveryPort is { } dp)
            {
                _discovery = new DiscoveryResponder(dp, BuildDiscoveryReply, _limiter, _log);
                _discovery.Start();
            }
            _log.Add(LogCategory.System, $"Serwer uruchomiony na porcie {BoundPort} (HTTPS/WSS).");
        }
        catch (Exception ex)
        {
            LastError = ex.Message;
            _log.Add(LogCategory.Error, $"Nie udało się uruchomić serwera: {ex.Message}");
            await StopAsync();
            throw;
        }
    }

    public async Task StopAsync()
    {
        _volume.Changed -= OnVolumeChanged;
        _media.Changed -= OnMediaChanged;
        _mixer.Changed -= OnMixerChanged;
        _devices.Changed -= OnDevicesChanged;
        _macros.Changed -= OnMacrosChanged;
        _focus.Changed -= OnFocusChanged;
        _sensors.Updated -= OnStats;
        _registry.Revoked -= OnRevoked;
        _registry.Changed -= OnRegistryChanged;
        _discovery?.Dispose();
        _discovery = null;
        foreach (var s in _sessions.Values) s.Abort();
        lock (_stateLock)
        {
            if (_sensorsRunning) { _sensors.Stop(); _sensorsRunning = false; }
            if (_mixerRunning) { _mixer.Stop(); _mixerRunning = false; }
            if (_focusRunning) { _focus.Stop(); _focusRunning = false; }
        }
        var app = _app;
        _app = null;
        if (app is not null)
        {
            try
            {
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                await app.StopAsync(cts.Token);
            }
            catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException) { }
            await app.DisposeAsync();
            _log.Add(LogCategory.System, "Serwer zatrzymany.");
        }
        _sessions.Clear();
        ClientsChanged?.Invoke();
    }

    public async ValueTask DisposeAsync() => await StopAsync();

    /// <summary>Wywoływane po zmianie interwału w ustawieniach.</summary>
    public void RefreshStatsInterval()
    {
        lock (_stateLock) ApplySensorInterval();
    }

    /// <summary>
    /// Interwał statystyk = najkrótszy interwał zażądany przez subskrybentów (<c>statsIntervalMs</c> w <c>subscribe</c>,
    /// 250–10000 ms); klienci bez żądania używają wartości z ustawień komputera.
    /// </summary>
    private int DesiredSensorInterval()
    {
        var requested = _sessions.Values
            .Where(s => s.Wants("stats") && s.Device.Permissions.Contains(Permissions.Monitor))
            .Select(s => s.StatsIntervalMs ?? _opt.StatsIntervalMs())
            .ToList();
        return requested.Count > 0 ? Math.Clamp(requested.Min(), 250, 10_000) : _opt.StatsIntervalMs();
    }

    private void ApplySensorInterval()
    {
        if (!_sensorsRunning) return;
        var desired = DesiredSensorInterval();
        if (desired == _runningInterval) return;
        _sensors.Stop();
        _sensors.Start(_runningInterval = desired);
    }

    // ---------------------------------------------------------------- endpoints

    private static readonly System.Text.RegularExpressions.Regex ThumbId = new("^[0-9a-f]{8,64}$", System.Text.RegularExpressions.RegexOptions.Compiled);

    private void MapEndpoints(WebApplication app)
    {
        app.Use(async (ctx, next) =>
        {
            var ip = ctx.Connection.RemoteIpAddress;
            if (!LanFilter.IsAllowed(ip))
            {
                _log.Add(LogCategory.Security, $"Odrzucono połączenie spoza sieci lokalnej: {ip}");
                ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
                return;
            }
            var key = Key(ip);
            if (_limiter.IsBlocked("auth:" + key) || !_limiter.TryAcquire("ip:" + key, 300, TimeSpan.FromSeconds(10)))
            {
                ctx.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                return;
            }
            ctx.Response.Headers["Cache-Control"] = "no-store";
            ctx.Response.Headers["X-Content-Type-Options"] = "nosniff";
            await next();
        });

        app.MapGet("/api/v1/info", (HttpContext ctx) =>
            Reply(ctx, 200, new ServerInfo("HandDeck", ProtocolConstants.Version, _opt.ServerId, _opt.ComputerName, _pairing.IsActive)));

        app.MapPost("/api/v1/pair", async (HttpContext ctx) =>
        {
            var ip = Key(ctx.Connection.RemoteIpAddress);
            if (!_limiter.TryAcquire("pair:" + ip, 5, TimeSpan.FromMinutes(1)))
            {
                _log.Add(LogCategory.Security, $"Zbyt wiele prób parowania z {ip}.");
                await Reply(ctx, 429, new { error = "rate_limited" });
                return;
            }
            var req = await ReadBody<PairRequest>(ctx);
            if (req is null) { await Reply(ctx, 400, new { error = "invalid_request" }); return; }
            var outcome = _pairing.Redeem(req);
            switch (outcome.Result)
            {
                case PairingResult.Ok:
                    _log.Add(LogCategory.Connection, $"Sparowano urządzenie \"{req.DeviceName}\" ({ip}).");
                    var dev = _registry.Get(req.DeviceId);
                    await Reply(ctx, 200, new PairResponse(outcome.Token!, _opt.ServerId, _opt.ComputerName,
                        dev?.Permissions.ToArray() ?? [], _opt.Certificate.Fingerprint));
                    break;
                case PairingResult.InvalidInput:
                    await Reply(ctx, 400, new { error = "invalid_request" });
                    break;
                default:
                    _log.Add(LogCategory.Security, $"Nieudane parowanie z {ip}: {outcome.Result}.");
                    await Reply(ctx, 403, new { error = outcome.Result.ToString() });
                    break;
            }
        });

        app.MapDelete("/api/v1/pair", async (HttpContext ctx) =>
        {
            var dev = await AuthenticateAsync(ctx, mutating: true);
            if (dev is null) return;
            _registry.Revoke(dev.Id);
            _log.Add(LogCategory.Connection, $"Urządzenie \"{dev.Name}\" samo usunęło parowanie.");
            await Reply(ctx, 200, new { ok = true });
        });

        app.MapGet("/api/v1/ping", async (HttpContext ctx) =>
        {
            if (await AuthenticateAsync(ctx, mutating: false) is null) return;
            await Reply(ctx, 200, new PingResponse(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()));
        });

        app.MapGet("/api/v1/state", async (HttpContext ctx) =>
        {
            var dev = await AuthenticateAsync(ctx, mutating: false);
            if (dev is null) return;
            await Reply(ctx, 200, new StateResponse(
                dev.Permissions.Contains(Permissions.Volume) ? _volume.Get() : new VolumeState(0, false, false, null),
                dev.Permissions.Contains(Permissions.Media) ? _media.Get() : MediaState.None,
                dev.Permissions.Contains(Permissions.Monitor) ? _sensors.Latest : null));
        });

        app.MapPost("/api/v1/volume", async (HttpContext ctx) =>
        {
            var dev = await AuthenticateAsync(ctx, mutating: true, Permissions.Volume);
            if (dev is null) return;
            var req = await ReadBody<VolumeRequest>(ctx);
            if (req is null || !ValidVolume(req)) { await Reply(ctx, 400, new { error = "invalid_request" }); return; }
            if (!ApplyVolume(dev, req)) { await Reply(ctx, 503, new { error = "audio_unavailable" }); return; }
            await Reply(ctx, 200, _volume.Get());
        });

        app.MapGet("/api/v1/macros", async (HttpContext ctx) =>
        {
            if (await AuthenticateAsync(ctx, mutating: false, Permissions.Macros) is null) return;
            await Reply(ctx, 200, _macros.Catalog());
        });

        app.MapPost("/api/v1/macros/run", async (HttpContext ctx) =>
        {
            var dev = await AuthenticateAsync(ctx, mutating: true, Permissions.Macros);
            if (dev is null) return;
            var req = await ReadBody<MacroRunRequest>(ctx);
            if (req is null || req.ButtonId is null || !MacroIdRegex.IsMatch(req.ButtonId)) { await Reply(ctx, 400, new { error = "invalid_request" }); return; }
            if (!_limiter.TryAcquire("macro:" + dev.Id, 20, TimeSpan.FromMinutes(1)))
            {
                _log.Add(LogCategory.Security, $"Urządzenie \"{dev.Name}\" przekroczyło limit uruchomień makr.");
                await Reply(ctx, 429, new { error = "rate_limited" });
                return;
            }
            if (req.ChoiceId is { } cid && !MacroIdRegex.IsMatch(cid)) { await Reply(ctx, 400, new { error = "invalid_request" }); return; }
            var result = await _macros.RunAsync(req.ButtonId, req.Confirmed, dev.Name, req.ChoiceId);
            switch (result.Status)
            {
                case MacroRunStatus.Started: await Reply(ctx, 202, new { status = "started" }); break;
                case MacroRunStatus.NotFound: await Reply(ctx, 404, new { error = "macro_not_found" }); break;
                case MacroRunStatus.ConfirmationRequired: await Reply(ctx, 409, new { error = "confirmation_required" }); break;
                case MacroRunStatus.Disabled: await Reply(ctx, 503, new { error = "macros_disabled" }); break;
                case MacroRunStatus.Busy: await Reply(ctx, 429, new { error = "busy" }); break;
                default: await Reply(ctx, 422, new { error = result.Error ?? "invalid_macro" }); break;
            }
        });

        app.MapGet("/api/v1/focus", async (HttpContext ctx) =>
        {
            if (await AuthenticateAsync(ctx, mutating: false, Permissions.Monitor) is null) return;
            await Reply(ctx, 200, _focus.Get());
        });

        app.MapGet("/api/v1/macros/icon/{id}", async (HttpContext ctx, string id) =>
        {
            if (await AuthenticateAsync(ctx, mutating: false, Permissions.Macros) is null) return;
            var bytes = ThumbId.IsMatch(id) ? _macros.GetIcon(id) : null;
            if (bytes is null) { ctx.Response.StatusCode = 404; return; }
            ctx.Response.ContentType = "image/png";
            ctx.Response.Headers["Cache-Control"] = "private, max-age=3600";
            await ctx.Response.Body.WriteAsync(bytes);
        });

        app.MapGet("/api/v1/audio/devices", async (HttpContext ctx) =>
        {
            if (await AuthenticateAsync(ctx, mutating: false, Permissions.AudioDevices) is null) return;
            await Reply(ctx, 200, _devices.Get());
        });

        app.MapPost("/api/v1/audio/devices/default", async (HttpContext ctx) =>
        {
            var dev = await AuthenticateAsync(ctx, mutating: true, Permissions.AudioDevices);
            if (dev is null) return;
            var req = await ReadBody<AudioDeviceSetRequest>(ctx);
            if (req is null || !ValidAudioDevice(req)) { await Reply(ctx, 400, new { error = "invalid_request" }); return; }
            if (!ApplyAudioDevice(dev, req)) { await Reply(ctx, 404, new { error = "device_not_found" }); return; }
            await Reply(ctx, 200, _devices.Get());
        });

        app.MapGet("/api/v1/mixer", async (HttpContext ctx) =>
        {
            if (await AuthenticateAsync(ctx, mutating: false, Permissions.Volume) is null) return;
            await Reply(ctx, 200, _mixer.Get());
        });

        app.MapPost("/api/v1/mixer/session", async (HttpContext ctx) =>
        {
            var dev = await AuthenticateAsync(ctx, mutating: true, Permissions.Volume);
            if (dev is null) return;
            var req = await ReadBody<MixerSetRequest>(ctx);
            if (req is null || !ValidMixer(req)) { await Reply(ctx, 400, new { error = "invalid_request" }); return; }
            if (!ApplyMixer(dev, req)) { await Reply(ctx, 404, new { error = "session_not_found" }); return; }
            await Reply(ctx, 200, _mixer.Get());
        });

        app.MapGet("/api/v1/mixer/icon/{id}", async (HttpContext ctx, string id) =>
        {
            if (await AuthenticateAsync(ctx, mutating: false, Permissions.Volume) is null) return;
            var bytes = ThumbId.IsMatch(id) ? _mixer.GetIcon(id) : null;
            if (bytes is null) { ctx.Response.StatusCode = 404; return; }
            ctx.Response.ContentType = "image/png";
            ctx.Response.Headers["Cache-Control"] = "private, max-age=3600";
            await ctx.Response.Body.WriteAsync(bytes);
        });

        app.MapPost("/api/v1/media/command", async (HttpContext ctx) =>
        {
            var dev = await AuthenticateAsync(ctx, mutating: true, Permissions.Media);
            if (dev is null) return;
            var req = await ReadBody<MediaCommandRequest>(ctx);
            if (req is null || !ValidMedia(req)) { await Reply(ctx, 400, new { error = "invalid_request" }); return; }
            var ok = await ApplyMediaAsync(dev, req);
            await Reply(ctx, ok ? 200 : 409, ok ? _media.Get() : new { error = "command_not_supported" });
        });

        app.MapGet("/api/v1/media/thumbnail/{id}", async (HttpContext ctx, string id) =>
        {
            if (await AuthenticateAsync(ctx, mutating: false, Permissions.Media) is null) return;
            var bytes = ThumbId.IsMatch(id) ? _media.GetThumbnail(id) : null;
            if (bytes is null) { ctx.Response.StatusCode = 404; return; }
            ctx.Response.ContentType = bytes.Length > 4 && bytes[0] == 0x89 && bytes[1] == 0x50 ? "image/png" : "image/jpeg";
            ctx.Response.Headers["Cache-Control"] = "private, max-age=3600";
            await ctx.Response.Body.WriteAsync(bytes);
        });

        app.MapGet("/api/v1/dashboard/{id}", async (HttpContext ctx, string id) =>
        {
            var device = await AuthenticateAsync(ctx, mutating: false);
            if (device is null) return;
            var request = Layouts.Peek(device.Id);
            if (request?.Id != id) { ctx.Response.StatusCode = 404; return; }
            await Reply(ctx, 200, request);
        });

        app.MapPost("/api/v1/dashboard/{id}", async (HttpContext ctx, string id) =>
        {
            var device = await AuthenticateAsync(ctx, mutating: true);
            if (device is null) return;
            if (Layouts.Peek(device.Id)?.Id != id) { ctx.Response.StatusCode = 409; return; }
            var limit = ctx.Features.Get<Microsoft.AspNetCore.Http.Features.IHttpMaxRequestBodySizeFeature>();
            if (limit is { IsReadOnly: false }) limit.MaxRequestBodySize = 1_000_000;
            var result = await ReadBody<LayoutReply>(ctx);
            if (result == null || result.Id != id || !Layouts.Complete(device.Id, result))
            {
                ctx.Response.StatusCode = 422;
                return;
            }
            await Reply(ctx, 200, new { ok = true });
        });

        app.Map("/ws", HandleWebSocketAsync);
    }

    // ---------------------------------------------------------------- helpers

    private static string Key(IPAddress? ip) => (ip is { IsIPv4MappedToIPv6: true } ? ip.MapToIPv4() : ip)?.ToString() ?? "?";

    private static Task Reply(HttpContext ctx, int status, object body)
    {
        ctx.Response.StatusCode = status;
        return ctx.Response.WriteAsJsonAsync(body, body.GetType(), Json.Options);
    }

    private static async Task<T?> ReadBody<T>(HttpContext ctx) where T : class
    {
        try { return await JsonSerializer.DeserializeAsync<T>(ctx.Request.Body, Json.Options, ctx.RequestAborted); }
        catch (Exception ex) when (ex is JsonException or Microsoft.AspNetCore.Http.BadHttpRequestException or InvalidOperationException) { return null; }
    }

    private void RegisterAuthFailure(HttpContext ctx, string reason)
    {
        var ip = Key(ctx.Connection.RemoteIpAddress);
        _log.Add(LogCategory.Security, $"Nieautoryzowany dostęp ({reason}): {ctx.Request.Method} {ctx.Request.Path} z {ip}.");
        if (!_limiter.TryAcquire("authfail:" + ip, 10, TimeSpan.FromMinutes(5)))
        {
            _limiter.Block("auth:" + ip, TimeSpan.FromMinutes(5));
            _log.Add(LogCategory.Security, $"Zablokowano {ip} na 5 minut (zbyt wiele nieudanych prób).");
        }
    }

    private PairedDevice? AuthenticateToken(HttpContext ctx)
    {
        var h = ctx.Request.Headers.Authorization.ToString();
        var token = h.StartsWith("Bearer ", StringComparison.Ordinal) ? h[7..].Trim() : null;
        return _registry.Authenticate(token, Key(ctx.Connection.RemoteIpAddress));
    }

    /// <summary>Uwierzytelnia, sprawdza uprawnienie oraz (dla żądań modyfikujących) nonce i znacznik czasu.</summary>
    private async Task<PairedDevice?> AuthenticateAsync(HttpContext ctx, bool mutating, string? permission = null)
    {
        var dev = AuthenticateToken(ctx);
        if (dev is null)
        {
            RegisterAuthFailure(ctx, "token");
            await Reply(ctx, 401, new { error = "unauthorized" });
            return null;
        }
        if (permission is not null && !dev.Permissions.Contains(permission))
        {
            _log.Add(LogCategory.Security, $"Urządzenie \"{dev.Name}\" próbowało użyć uprawnienia '{permission}' bez zgody.");
            await Reply(ctx, 403, new { error = "forbidden" });
            return null;
        }
        if (mutating)
        {
            var r = _replay.Check(dev.Id, ctx.Request.Headers[ProtocolConstants.HeaderNonce], ctx.Request.Headers[ProtocolConstants.HeaderTimestamp]);
            if (r != ReplayGuard.Result.Ok)
            {
                _log.Add(LogCategory.Security, $"Odrzucono żądanie urządzenia \"{dev.Name}\": {r}.");
                await Reply(ctx, r == ReplayGuard.Result.BadFormat ? 400 : 409, new { error = "replay_" + r });
                return null;
            }
        }
        return dev;
    }

    private static bool ValidVolume(VolumeRequest r) => (r.Level is null or (>= 0 and <= 100)) && (r.Level is not null || r.Muted is not null);

    private static readonly System.Text.RegularExpressions.Regex MixerIdRegex = new("^[0-9a-f]{16}$", System.Text.RegularExpressions.RegexOptions.Compiled);

    private static bool ValidMixer(MixerSetRequest r) =>
        r.SessionId is not null && MixerIdRegex.IsMatch(r.SessionId)
        && (r.Level is null or (>= 0 and <= 100)) && (r.Level is not null || r.Muted is not null);

    private static readonly System.Text.RegularExpressions.Regex MacroIdRegex = new("^[0-9a-f]{32}$", System.Text.RegularExpressions.RegexOptions.Compiled);

    private static bool ValidAudioDevice(AudioDeviceSetRequest r) =>
        r.Flow is "output" or "input" && r.DeviceId is not null && MixerIdRegex.IsMatch(r.DeviceId);

    private bool ApplyAudioDevice(PairedDevice dev, AudioDeviceSetRequest req)
    {
        var ok = _devices.SetDefault(req.Flow, req.DeviceId);
        if (ok) _log.Add(LogCategory.Action, $"\"{dev.Name}\": zmiana urządzenia audio ({req.Flow})");
        return ok;
    }

    private bool ApplyMixer(PairedDevice dev, MixerSetRequest req)
    {
        var ok = _mixer.Set(req.SessionId, req.Level, req.Muted);
        if (ok) _log.Add(LogCategory.Action, $"\"{dev.Name}\": mikser" + (req.Level is { } l ? $" = {l}%" : "") + (req.Muted is { } m ? $", wyciszenie = {m}" : ""));
        return ok;
    }

    private static bool ValidMedia(MediaCommandRequest r) =>
        r.Command is not null && MediaCommands.All.Contains(r.Command)
        && (r.Command != MediaCommands.Seek || r.PositionMs is >= 0 and <= 7L * 24 * 3600 * 1000);

    private bool ApplyVolume(PairedDevice dev, VolumeRequest req)
    {
        var ok = _volume.Set(req.Level, req.Muted);
        if (ok) _log.Add(LogCategory.Action, $"\"{dev.Name}\": głośność" + (req.Level is { } l ? $" = {l}%" : "") + (req.Muted is { } m ? $", wyciszenie = {m}" : ""));
        return ok;
    }

    private async Task<bool> ApplyMediaAsync(PairedDevice dev, MediaCommandRequest req)
    {
        var ok = await _media.CommandAsync(req.Command, req.PositionMs);
        if (ok) _log.Add(LogCategory.Action, $"\"{dev.Name}\": multimedia → {req.Command}");
        return ok;
    }

    private DiscoveryReply BuildDiscoveryReply() => new("HandDeck", ProtocolConstants.Version, _opt.ServerId, _opt.ComputerName, BoundPort,
        _opt.Certificate.Fingerprint, NetworkInfo.GetEndpoints().Select(e => e.Address.ToString()).ToArray());

    // ---------------------------------------------------------------- websocket

    private async Task HandleWebSocketAsync(HttpContext ctx)
    {
        if (!ctx.WebSockets.IsWebSocketRequest) { ctx.Response.StatusCode = 400; return; }
        var dev = AuthenticateToken(ctx);
        if (dev is null) { RegisterAuthFailure(ctx, "ws-token"); ctx.Response.StatusCode = 401; return; }

        using var ws = await ctx.WebSockets.AcceptWebSocketAsync();
        var kind = NetworkInfo.KindOfLocalAddress(ctx.Connection.LocalIpAddress);
        var session = new ClientSession(dev, Key(ctx.Connection.RemoteIpAddress), kind, ws);
        _sessions[session.Id] = session;
        _log.Add(LogCategory.Connection, $"Połączono \"{dev.Name}\" ({session.Remote}, {kind}).");
        ClientsChanged?.Invoke();
        try
        {
            session.Send(new { type = "hello", data = new { serverId = _opt.ServerId, name = _opt.ComputerName, protocol = ProtocolConstants.Version, permissions = dev.Permissions, transport = TransportName(kind), time = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() } });
            await session.RunAsync(msg => OnClientMessageAsync(session, msg));
        }
        finally
        {
            _sessions.TryRemove(session.Id, out _);
            session.Dispose();
            Layouts.Disconnect(dev.Id);
            _log.Add(LogCategory.Connection, $"Rozłączono \"{dev.Name}\" ({session.Remote}).");
            ClientsChanged?.Invoke();
            UpdateSensorState();
            UpdateMixerState();
        }
    }

    public static string TransportName(ConnectionKind k) => k switch
    {
        ConnectionKind.Wifi => "wifi",
        ConnectionKind.Ethernet => "ethernet",
        ConnectionKind.UsbTether => "usb",
        _ => "other",
    };

    private async Task OnClientMessageAsync(ClientSession s, JsonElement msg)
    {
        var type = msg.TryGetProperty("type", out var t) && t.ValueKind == JsonValueKind.String ? t.GetString() : null;
        switch (type)
        {
            case "ping":
                s.Send(new { type = "pong", dashboard = Layouts.Peek(s.Device.Id)?.Id, t = msg.TryGetProperty("t", out var tv) && tv.TryGetInt64(out var tl) ? tl : 0 });
                break;
            case "latency":
                if (msg.TryGetProperty("ms", out var ms) && ms.TryGetInt32(out var lat) && lat is >= 0 and < 60_000)
                {
                    s.LatencyMs = lat;
                    ClientsChanged?.Invoke();
                }
                break;
            case "subscribe":
                s.Subscribe(msg);
                SendInitialState(s);
                UpdateSensorState();
                UpdateMixerState();
                UpdateFocusState();
                break;
            case "cmd":
                await HandleCommandAsync(s, msg);
                break;
            default:
                s.Send(new { type = "error", data = new { error = "unknown_message" } });
                break;
        }
    }

    private void SendInitialState(ClientSession s)
    {
        if (s.Wants("volume")) s.Send(new { type = "volume", data = _volume.Get() });
        if (s.Wants("media")) s.Send(new { type = "media", data = _media.Get() });
        if (s.Wants("stats") && _sensors.Latest is { } st) s.Send(new { type = "stats", data = st });
        if (s.Wants("mixer") && s.Device.Permissions.Contains(Permissions.Volume)) s.Send(new { type = "mixer", data = _mixer.Get() });
        if (s.Wants("devices") && s.Device.Permissions.Contains(Permissions.AudioDevices)) s.Send(new { type = "devices", data = _devices.Get() });
        if (s.Wants("macros") && s.Device.Permissions.Contains(Permissions.Macros)) s.Send(new { type = "macros", data = _macros.Catalog() });
        if (s.Wants("focus") && s.Device.Permissions.Contains(Permissions.Monitor)) s.Send(new { type = "focus", data = _focus.Get() });
    }

    private async Task HandleCommandAsync(ClientSession s, JsonElement msg)
    {
        var id = msg.TryGetProperty("id", out var idp) && idp.ValueKind == JsonValueKind.String ? idp.GetString() : null;
        void Ack(bool ok, string? error = null) => s.Send(new { type = "ack", id, ok, error = ok ? null : error });

        if (!_limiter.TryAcquire("cmd:" + s.Device.Id, 40, TimeSpan.FromSeconds(1))) { Ack(false, "rate_limited"); return; }
        var ts = msg.TryGetProperty("ts", out var tsp) ? (tsp.ValueKind == JsonValueKind.Number ? tsp.GetRawText() : tsp.GetString()) : null;
        var r = _replay.Check(s.Device.Id, id, ts);
        if (r != ReplayGuard.Result.Ok)
        {
            _log.Add(LogCategory.Security, $"Odrzucono polecenie WS urządzenia \"{s.Device.Name}\": {r}.");
            Ack(false, "replay_" + r);
            return;
        }

        var action = msg.TryGetProperty("action", out var ap) && ap.ValueKind == JsonValueKind.String ? ap.GetString() : null;
        switch (action)
        {
            case "volume.set":
            {
                if (!s.Device.Permissions.Contains(Permissions.Volume)) { Ack(false, "forbidden"); return; }
                int? level = msg.TryGetProperty("level", out var lv) && lv.TryGetInt32(out var li) ? li : null;
                bool? muted = msg.TryGetProperty("muted", out var mu) && mu.ValueKind is JsonValueKind.True or JsonValueKind.False ? mu.GetBoolean() : null;
                var req = new VolumeRequest(level, muted);
                if (!ValidVolume(req)) { Ack(false, "invalid_request"); return; }
                Ack(ApplyVolume(s.Device, req), "audio_unavailable");
                break;
            }
            case "audio.setDefault":
            {
                if (!s.Device.Permissions.Contains(Permissions.AudioDevices)) { Ack(false, "forbidden"); return; }
                var flow = msg.TryGetProperty("flow", out var fp) && fp.ValueKind == JsonValueKind.String ? fp.GetString() : null;
                var did = msg.TryGetProperty("deviceId", out var dp) && dp.ValueKind == JsonValueKind.String ? dp.GetString() : null;
                var req = new AudioDeviceSetRequest(flow ?? "", did ?? "");
                if (!ValidAudioDevice(req)) { Ack(false, "invalid_request"); return; }
                Ack(ApplyAudioDevice(s.Device, req), "device_not_found");
                break;
            }
            case "mixer.set":
            {
                if (!s.Device.Permissions.Contains(Permissions.Volume)) { Ack(false, "forbidden"); return; }
                var sid = msg.TryGetProperty("sessionId", out var sp) && sp.ValueKind == JsonValueKind.String ? sp.GetString() : null;
                int? level = msg.TryGetProperty("level", out var lv) && lv.TryGetInt32(out var li) ? li : null;
                bool? muted = msg.TryGetProperty("muted", out var mu) && mu.ValueKind is JsonValueKind.True or JsonValueKind.False ? mu.GetBoolean() : null;
                var req = new MixerSetRequest(sid ?? "", level, muted);
                if (!ValidMixer(req)) { Ack(false, "invalid_request"); return; }
                Ack(ApplyMixer(s.Device, req), "session_not_found");
                break;
            }
            case "media.command":
            {
                if (!s.Device.Permissions.Contains(Permissions.Media)) { Ack(false, "forbidden"); return; }
                var cmd = msg.TryGetProperty("command", out var cp) && cp.ValueKind == JsonValueKind.String ? cp.GetString() : null;
                long? pos = msg.TryGetProperty("positionMs", out var pp) && pp.TryGetInt64(out var pl) ? pl : null;
                var req = new MediaCommandRequest(cmd ?? "", pos);
                if (!ValidMedia(req)) { Ack(false, "invalid_request"); return; }
                Ack(await ApplyMediaAsync(s.Device, req), "command_not_supported");
                break;
            }
            default:
                Ack(false, "unknown_action");
                break;
        }
    }

    // ---------------------------------------------------------------- broadcast

    private void Broadcast(string channel, string permission, object message)
    {
        string? json = null;
        foreach (var s in _sessions.Values)
        {
            if (!s.Wants(channel) || !s.Device.Permissions.Contains(permission)) continue;
            json ??= JsonSerializer.Serialize(message, Json.Options);
            s.SendRaw(json);
        }
    }

    private void OnVolumeChanged(VolumeState v) => Broadcast("volume", Permissions.Volume, new { type = "volume", data = v });
    private void OnMacrosChanged()
    {
        if (!_sessions.Values.Any(s => s.Wants("macros"))) return;
        Broadcast("macros", Permissions.Macros, new { type = "macros", data = _macros.Catalog() });
    }

    private void OnDevicesChanged()
    {
        if (!_sessions.Values.Any(s => s.Wants("devices"))) return; // nikt nie słucha – nie enumerujemy urządzeń
        Broadcast("devices", Permissions.AudioDevices, new { type = "devices", data = _devices.Get() });
    }
    private void OnMixerChanged(MixerState m) => Broadcast("mixer", Permissions.Volume, new { type = "mixer", data = m });
    private void OnMediaChanged(MediaState m) => Broadcast("media", Permissions.Media, new { type = "media", data = m });
    private void OnStats(StatsSnapshot st) => Broadcast("stats", Permissions.Monitor, new { type = "stats", data = st });
    private void OnFocusChanged(FocusState f) => Broadcast("focus", Permissions.Monitor, new { type = "focus", data = f });

    private void OnRevoked(PairedDevice dev)
    {
        foreach (var s in _sessions.Values.Where(s => s.Device.Id == dev.Id)) s.Abort();
    }

    private void OnRegistryChanged()
    {
        foreach (var s in _sessions.Values) s.Send(new { type = "permissions", data = s.Device.Permissions });
        UpdateSensorState();
        UpdateMixerState();
        UpdateFocusState();
    }

    /// <summary>Odpytywanie sesji audio (mikser) działa tylko, gdy ktoś subskrybuje kanał mixer.</summary>
    private void UpdateMixerState()
    {
        lock (_stateLock)
        {
            var needed = _sessions.Values.Any(s => s.Wants("mixer") && s.Device.Permissions.Contains(Permissions.Volume));
            if (needed && !_mixerRunning) { _mixer.Start(); _mixerRunning = true; }
            else if (!needed && _mixerRunning) { _mixer.Stop(); _mixerRunning = false; }
        }
    }

    /// <summary>Okno na pierwszym planie odpytywane tylko przy subskrypcji kanału focus.</summary>
    private void UpdateFocusState()
    {
        lock (_stateLock)
        {
            var needed = _sessions.Values.Any(s => s.Wants("focus") && s.Device.Permissions.Contains(Permissions.Monitor));
            if (needed && !_focusRunning) { _focus.Start(); _focusRunning = true; }
            else if (!needed && _focusRunning) { _focus.Stop(); _focusRunning = false; }
        }
    }

    /// <summary>Czujniki pracują tylko wtedy, gdy ktoś subskrybuje statystyki (oszczędność CPU).</summary>
    private void UpdateSensorState()
    {
        lock (_stateLock)
        {
            var needed = _sessions.Values.Any(s => s.Wants("stats") && s.Device.Permissions.Contains(Permissions.Monitor));
            if (needed && !_sensorsRunning)
            {
                _sensors.Start(_runningInterval = DesiredSensorInterval());
                _sensorsRunning = true;
            }
            else if (!needed && _sensorsRunning)
            {
                _sensors.Stop();
                _sensorsRunning = false;
            }
            else ApplySensorInterval(); // zmiana żądanego interwału lub odejście najszybszego klienta
        }
    }
}
