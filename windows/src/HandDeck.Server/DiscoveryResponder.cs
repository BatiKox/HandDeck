using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using HandDeck.Core.Logging;
using HandDeck.Core.Protocol;
using HandDeck.Core.Security;

namespace HandDeck.Server;

/// <summary>
/// Odpowiada na UDP broadcast "HANDDECK_DISCOVER_V1" (tylko z sieci lokalnych). Odpowiedź zawiera wyłącznie dane
/// publiczne (nazwa, port, odcisk certyfikatu, adresy) – żadnych sekretów. Działa także na interfejsie USB tethering.
/// </summary>
internal sealed class DiscoveryResponder : IDisposable
{
    private readonly int _port;
    private readonly Func<DiscoveryReply> _reply;
    private readonly RateLimiter _limiter;
    private readonly ActivityLog _log;
    private readonly CancellationTokenSource _cts = new();
    private UdpClient? _udp;
    private Task? _loop;

    public DiscoveryResponder(int port, Func<DiscoveryReply> reply, RateLimiter limiter, ActivityLog log)
    {
        _port = port;
        _reply = reply;
        _limiter = limiter;
        _log = log;
    }

    public void Start()
    {
        try
        {
            _udp = new UdpClient(AddressFamily.InterNetwork);
            _udp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            _udp.Client.Bind(new IPEndPoint(IPAddress.Any, _port));
            _loop = Task.Run(LoopAsync);
        }
        catch (SocketException ex)
        {
            _log.Add(LogCategory.Error, $"Wykrywanie w sieci (UDP {_port}) niedostępne: {ex.Message}");
            _udp?.Dispose();
            _udp = null;
        }
    }

    private async Task LoopAsync()
    {
        var udp = _udp!;
        while (!_cts.IsCancellationRequested)
        {
            try
            {
                var r = await udp.ReceiveAsync(_cts.Token);
                if (r.Buffer.Length > 64 || !LanFilter.IsAllowed(r.RemoteEndPoint.Address)) continue;
                if (Encoding.ASCII.GetString(r.Buffer) != ProtocolConstants.DiscoveryRequest) continue;
                if (!_limiter.TryAcquire("disc:" + r.RemoteEndPoint.Address, 10, TimeSpan.FromSeconds(5))) continue;
                var data = JsonSerializer.SerializeToUtf8Bytes(_reply(), Json.Options);
                await udp.SendAsync(data, r.RemoteEndPoint, _cts.Token);
            }
            catch (OperationCanceledException) { break; }
            catch (ObjectDisposedException) { break; }
            catch (SocketException) { /* np. ICMP port unreachable – ignoruj */ }
        }
    }

    public void Dispose()
    {
        _cts.Cancel();
        _udp?.Dispose();
        try { _loop?.Wait(500); } catch { }
        _cts.Dispose();
    }
}
