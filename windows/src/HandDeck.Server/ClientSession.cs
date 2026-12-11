using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;
using HandDeck.Core.Network;
using HandDeck.Core.Protocol;
using HandDeck.Core.Security;

namespace HandDeck.Server;

/// <summary>Pojedyncze połączenie WebSocket: kolejka wysyłki (bez równoległych SendAsync), subskrypcje, limity.</summary>
internal sealed class ClientSession : IDisposable
{
    private const int MaxMessageBytes = 4096;
    private static readonly TimeSpan IdleTimeout = TimeSpan.FromSeconds(90);

    private readonly WebSocket _ws;
    private readonly Channel<string> _out = Channel.CreateBounded<string>(new BoundedChannelOptions(64) { FullMode = BoundedChannelFullMode.DropOldest, SingleReader = true });
    private readonly CancellationTokenSource _cts = new();
    private volatile bool _volume, _media, _stats, _mixer, _devices, _macros;

    public ClientSession(PairedDevice device, string remote, ConnectionKind kind, WebSocket ws)
    {
        Device = device;
        Remote = remote;
        Kind = kind;
        _ws = ws;
        ConnectedAt = DateTimeOffset.UtcNow;
    }

    public Guid Id { get; } = Guid.NewGuid();
    public PairedDevice Device { get; }
    public string Remote { get; }
    public ConnectionKind Kind { get; }
    public DateTimeOffset ConnectedAt { get; }
    public int? LatencyMs { get; set; }
    /// <summary>Interwał statystyk żądany przez klienta (ms, 250–10000); null = domyślny z ustawień komputera.</summary>
    public int? StatsIntervalMs { get; private set; }

    public ClientView ToView() => new(Device.Id, Device.Name, Remote, Kind, ConnectedAt, LatencyMs);

    public bool Wants(string channel) => channel switch { "volume" => _volume, "media" => _media, "stats" => _stats, "mixer" => _mixer, "devices" => _devices, "macros" => _macros, _ => false };

    public void Subscribe(JsonElement msg)
    {
        bool v = false, m = false, s = false, x = false, dv = false, mc = false;
        if (msg.TryGetProperty("channels", out var ch) && ch.ValueKind == JsonValueKind.Array)
            foreach (var c in ch.EnumerateArray())
                switch (c.ValueKind == JsonValueKind.String ? c.GetString() : null)
                {
                    case "volume": v = true; break;
                    case "media": m = true; break;
                    case "stats": s = true; break;
                    case "mixer": x = true; break;
                    case "devices": dv = true; break;
                    case "macros": mc = true; break;
                }
        _volume = v; _media = m; _stats = s; _mixer = x; _devices = dv; _macros = mc;
        StatsIntervalMs = msg.TryGetProperty("statsIntervalMs", out var iv) && iv.ValueKind == JsonValueKind.Number && iv.TryGetInt32(out var ms) ? Math.Clamp(ms, 250, 10_000) : null;
    }

    public void Send(object message) => SendRaw(JsonSerializer.Serialize(message, Json.Options));

    public void SendRaw(string json) => _out.Writer.TryWrite(json);

    public void Abort()
    {
        try { _cts.Cancel(); } catch (ObjectDisposedException) { }
    }

    public async Task RunAsync(Func<JsonElement, Task> onMessage)
    {
        var writer = WriteLoopAsync();
        var buffer = new byte[MaxMessageBytes];
        try
        {
            while (_ws.State == WebSocketState.Open && !_cts.IsCancellationRequested)
            {
                using var idle = CancellationTokenSource.CreateLinkedTokenSource(_cts.Token);
                idle.CancelAfter(IdleTimeout);
                var count = 0;
                WebSocketReceiveResult r;
                do
                {
                    r = await _ws.ReceiveAsync(new ArraySegment<byte>(buffer, count, buffer.Length - count), idle.Token);
                    if (r.MessageType == WebSocketMessageType.Close) return;
                    count += r.Count;
                    if (count >= buffer.Length && !r.EndOfMessage)
                    {
                        await CloseAsync(WebSocketCloseStatus.MessageTooBig);
                        return;
                    }
                } while (!r.EndOfMessage);

                if (r.MessageType != WebSocketMessageType.Text) { await CloseAsync(WebSocketCloseStatus.InvalidMessageType); return; }
                JsonDocument doc;
                try { doc = JsonDocument.Parse(new ReadOnlyMemory<byte>(buffer, 0, count)); }
                catch (JsonException) { Send(new { type = "error", data = new { error = "invalid_json" } }); continue; }
                using (doc)
                {
                    if (doc.RootElement.ValueKind != JsonValueKind.Object) continue;
                    await onMessage(doc.RootElement.Clone());
                }
            }
        }
        catch (OperationCanceledException) { }
        catch (WebSocketException) { }
        finally
        {
            _out.Writer.TryComplete();
            try { await writer; } catch { /* zakończenie pętli zapisu */ }
        }
    }

    private async Task CloseAsync(WebSocketCloseStatus status)
    {
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(2));
            await _ws.CloseOutputAsync(status, null, cts.Token);
        }
        catch (Exception ex) when (ex is WebSocketException or OperationCanceledException) { }
    }

    private async Task WriteLoopAsync()
    {
        try
        {
            await foreach (var json in _out.Reader.ReadAllAsync(CancellationToken.None))
            {
                if (_ws.State != WebSocketState.Open) break;
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(_cts.Token);
                cts.CancelAfter(TimeSpan.FromSeconds(10));
                await _ws.SendAsync(Encoding.UTF8.GetBytes(json), WebSocketMessageType.Text, true, cts.Token);
            }
        }
        catch (Exception ex) when (ex is WebSocketException or OperationCanceledException or ObjectDisposedException)
        {
            Abort();
        }
    }

    public void Dispose()
    {
        Abort();
        _cts.Dispose();
    }
}
