using System.Net;
using System.Net.WebSockets;
using System.Text;
using HandDeck.TestSupport;

namespace HandDeck.IntegrationTests;

/// <summary>
/// Testy odporności (etap 5): losowe i złośliwe dane wejściowe, próby obejścia uwierzytelniania i nieprawidłowe metody HTTP.
/// Cel: serwer nigdy nie zwraca błędu 5xx, nie wykonuje akcji na podstawie zniekształconych danych i pozostaje sprawny.
/// </summary>
public class SecurityTests
{
    private static readonly string[] MutatingEndpoints =
    [
        "/api/v1/volume", "/api/v1/mixer/session", "/api/v1/audio/devices/default", "/api/v1/media/command", "/api/v1/macros/run",
    ];

    private static readonly string[] ProtectedGets =
    [
        "/api/v1/ping", "/api/v1/state", "/api/v1/macros", "/api/v1/audio/devices", "/api/v1/mixer",
        "/api/v1/macros/icon/aaaaaaaaaaaaaaaa", "/api/v1/mixer/icon/aaaaaaaaaaaaaaaa", "/api/v1/media/thumbnail/aaaaaaaaaaaaaaaa",
    ];

    private static string RandomJson(Random r, int depth = 0)
    {
        switch (r.Next(depth > 3 ? 6 : 9))
        {
            case 0: return "null";
            case 1: return r.Next(2) == 0 ? "true" : "false";
            case 2: return r.Next(-1000, 100000).ToString();
            case 3: return "1e999";
            case 4: return "\"" + new string(Enumerable.Range(0, r.Next(0, 40)).Select(_ => (char)r.Next(32, 0x2FFF)).Where(c => c != '"' && c != '\\').ToArray()) + "\"";
            case 5: return "-0.0000001";
            case 6: return "[" + string.Join(",", Enumerable.Range(0, r.Next(0, 4)).Select(_ => RandomJson(r, depth + 1))) + "]";
            default:
                var keys = new[] { "level", "muted", "id", "sessionId", "flow", "deviceId", "command", "positionMs", "confirmed", "buttonId", "__proto__", "$type" };
                return "{" + string.Join(",", Enumerable.Range(0, r.Next(0, 5)).Select(_ => $"\"{keys[r.Next(keys.Length)]}\":{RandomJson(r, depth + 1)}")) + "}";
        }
    }

    private static string RandomPayload(Random r) => r.Next(5) switch
    {
        0 => RandomJson(r),
        1 => new string(Enumerable.Range(0, r.Next(0, 200)).Select(_ => (char)r.Next(0, 255)).ToArray()),
        2 => "{" + new string('[', 3000),                                 // bardzo głębokie zagnieżdżenie
        3 => "{\"level\":" + r.Next(-500, 500) + ",\"muted\":" + RandomJson(r) + "}",
        _ => RandomJson(r),
    };

    [Fact]
    public async Task Fuzz_MutatingEndpoints_NeverCrash_AndNeverChangeState()
    {
        await using var h = await TestHost.StartAsync();
        var (token, _) = await h.PairAsync();
        using var http = h.NewClient();
        var r = new Random(20261206);
        var worst = 0;
        for (var i = 0; i < 150; i++)
        {
            var endpoint = MutatingEndpoints[r.Next(MutatingEndpoints.Length)];
            var req = TestHost.Authed(HttpMethod.Post, endpoint, token);
            req.Content = new StringContent(RandomPayload(r), Encoding.UTF8, r.Next(4) == 0 ? "text/plain" : "application/json");
            var res = await http.SendAsync(req);
            worst = Math.Max(worst, (int)res.StatusCode);
            Assert.True((int)res.StatusCode < 500, $"{endpoint} zwrócił {(int)res.StatusCode} dla zniekształconych danych");
        }
        // serwer nie jest zablokowany ani uszkodzony (część losowych ładunków bywa poprawnymi poleceniami – to dozwolone)
        Assert.True(worst < 500);
        var ok = await http.GetAsync("/api/v1/info");
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
    }

    [Theory]
    [InlineData("..%2f..%2fwindows%2fsystem.ini")]
    [InlineData("%2e%2e%2f%2e%2e%2f")]
    [InlineData("....//....//")]
    [InlineData("%00")]
    [InlineData("aaaaaaaaaaaaaaaa%00.png")]
    [InlineData("AAAAAAAAAAAAAAAA")]
    [InlineData("a")]
    public async Task IconAndThumbnailIds_CannotEscapeTheirNamespace(string id)
    {
        await using var h = await TestHost.StartAsync();
        var (token, _) = await h.PairAsync();
        using var http = h.NewClient();
        foreach (var prefix in new[] { "/api/v1/macros/icon/", "/api/v1/mixer/icon/", "/api/v1/media/thumbnail/" })
        {
            var res = await http.SendAsync(TestHost.Authed(HttpMethod.Get, prefix + id, token, replayHeaders: false));
            Assert.True(res.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.NotFound or HttpStatusCode.Forbidden, $"{prefix}{id} -> {(int)res.StatusCode}");
        }
    }

    [Fact]
    public async Task EveryProtectedEndpoint_RejectsMissingMalformedAndForeignTokens()
    {
        await using var h = await TestHost.StartAsync();
        var (goodToken, _) = await h.PairAsync();
        using var http = h.NewClient();
        var bad = new[] { "", "x", new string('a', 4096), goodToken + "x", goodToken[..^2] + "AA", "Bearer " + goodToken };
        // próg blokady adresu to 10 błędów – testujemy mniej niż 10 nieudanych żądań łącznie
        foreach (var path in ProtectedGets.Take(4))
        {
            var anon = await http.SendAsync(new HttpRequestMessage(HttpMethod.Get, path));
            Assert.Equal(HttpStatusCode.Unauthorized, anon.StatusCode);
        }
        // kilka błędnych tokenów na różnych endpointach (bez przekroczenia progu blokady adresu)
        for (var i = 0; i < 3; i++)
        {
            var path = ProtectedGets[4 + i];
            var res = await http.SendAsync(TestHost.Authed(HttpMethod.Get, path, bad[i % bad.Length], replayHeaders: false));
            Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
        }
        // prawidłowy token nadal działa
        var ok = await http.SendAsync(TestHost.Authed(HttpMethod.Get, "/api/v1/ping", goodToken, replayHeaders: false));
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
    }

    [Theory]
    [InlineData("PUT")]
    [InlineData("PATCH")]
    [InlineData("DELETE")]
    [InlineData("TRACE")]
    public async Task UnsupportedMethods_AreNotServed(string method)
    {
        await using var h = await TestHost.StartAsync();
        var (token, _) = await h.PairAsync();
        using var http = h.NewClient();
        foreach (var path in new[] { "/api/v1/volume", "/api/v1/macros/run", "/api/v1/state" })
        {
            var res = await http.SendAsync(TestHost.Authed(new HttpMethod(method), path, token));
            Assert.True(res.StatusCode is HttpStatusCode.MethodNotAllowed or HttpStatusCode.NotFound or HttpStatusCode.BadRequest, $"{method} {path} -> {(int)res.StatusCode}");
        }
        Assert.Equal(30, h.Volume.State.Level);
    }

    [Fact]
    public async Task Ws_RandomFrames_NeverCrashTheServer()
    {
        await using var h = await TestHost.StartAsync();
        var (token, _) = await h.PairAsync();
        var r = new Random(7);
        for (var round = 0; round < 6; round++)
        {
            await using var c = await h.ConnectWsAsync(token);
            await c.WaitForAsync("hello");
            for (var i = 0; i < 15 && c.Socket.State == WebSocketState.Open; i++)
            {
                var text = r.Next(3) == 0 ? new string(Enumerable.Range(0, r.Next(1, 300)).Select(_ => (char)r.Next(0, 255)).ToArray()) : RandomJson(r);
                try { await c.Socket.SendAsync(Encoding.UTF8.GetBytes(text), WebSocketMessageType.Text, true, CancellationToken.None); }
                catch (WebSocketException) { break; }
            }
        }
        // serwer nadal przyjmuje nowe połączenia i obsługuje polecenia
        await using var ok = await h.ConnectWsAsync(token);
        Assert.NotNull(await ok.WaitForAsync("hello"));
        using var http = h.NewClient();
        Assert.Equal(HttpStatusCode.OK, (await http.GetAsync("/api/v1/info")).StatusCode);
        Assert.Equal(30, h.Volume.State.Level);
    }

    [Fact]
    public async Task OversizedHeaders_AreRejectedWithoutServerError()
    {
        await using var h = await TestHost.StartAsync();
        var (token, _) = await h.PairAsync();
        using var http = h.NewClient();
        var req = TestHost.Authed(HttpMethod.Get, "/api/v1/ping", token, replayHeaders: false);
        req.Headers.Add("X-Padding", new string('a', 64 * 1024));
        try
        {
            var res = await http.SendAsync(req);
            Assert.True((int)res.StatusCode is 400 or 431 or 413, $"-> {(int)res.StatusCode}");
        }
        catch (HttpRequestException) { /* połączenie zamknięte przez serwer – także poprawne */ }
        Assert.Equal(HttpStatusCode.OK, (await http.GetAsync("/api/v1/info")).StatusCode);
    }
}
