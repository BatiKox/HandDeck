using System.Net;
using System.Net.Http.Json;
using System.Net.WebSockets;
using HandDeck.Core.Logging;
using HandDeck.Core.Protocol;
using HandDeck.Core.Security;

using HandDeck.TestSupport;
namespace HandDeck.IntegrationTests;

public class PairingFlowTests
{
    [Fact]
    public async Task Info_IsPublic_AndDoesNotLeakSecrets()
    {
        await using var h = await TestHost.StartAsync();
        using var http = h.NewClient();
        var info = await http.GetFromJsonAsync<ServerInfo>("/api/v1/info", Json.Options);
        Assert.Equal("HandDeck", info!.App);
        Assert.Equal("test-server-id", info.ServerId);
    }

    [Fact]
    public async Task Pairing_WithValidProof_ReturnsTokenThatAuthenticates()
    {
        await using var h = await TestHost.StartAsync();
        var (token, _) = await h.PairAsync();
        using var http = h.NewClient();
        var res = await http.SendAsync(TestHost.Authed(HttpMethod.Get, "/api/v1/state", token, replayHeaders: false));
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var state = await res.Content.ReadFromJsonAsync<StateResponse>(Json.Options);
        Assert.Equal(30, state!.Volume.Level);
        Assert.Equal("Utwór", state.Media.Title);
    }

    [Fact]
    public async Task Pairing_WithWrongCode_IsForbidden_AndLogged()
    {
        await using var h = await TestHost.StartAsync();
        h.Pairing.Issue();
        using var http = h.NewClient();
        var nonce = Guid.NewGuid().ToString("N");
        var res = await http.PostAsJsonAsync("/api/v1/pair", new PairRequest("device-12345678", "x", nonce,
            PairingService.ComputeProof("AAAA-AAAA-AAAA-AAAA", h.Cert.Fingerprint, nonce, "device-12345678")), Json.Options);
        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
        Assert.Contains(h.Log.Snapshot(LogCategory.Security), e => e.Message.Contains("Nieudane parowanie"));
        Assert.Empty(h.Registry.List());
    }

    [Fact]
    public async Task Pairing_WithoutActiveCode_IsForbidden()
    {
        await using var h = await TestHost.StartAsync();
        using var http = h.NewClient();
        var res = await http.PostAsJsonAsync("/api/v1/pair", new PairRequest("device-12345678", "x", "nonce-12345678", new string('0', 64)), Json.Options);
        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
    }

    [Fact]
    public async Task Pairing_IsRateLimitedPerIp()
    {
        await using var h = await TestHost.StartAsync();
        h.Pairing.Issue();
        using var http = h.NewClient();
        HttpStatusCode last = 0;
        for (var i = 0; i < 7; i++)
        {
            var res = await http.PostAsJsonAsync("/api/v1/pair", new PairRequest("device-12345678", "x", "nonce-12345678", new string('0', 64)), Json.Options);
            last = res.StatusCode;
        }
        Assert.Equal(HttpStatusCode.TooManyRequests, last);
    }

    [Fact]
    public async Task Client_PinningToWrongFingerprint_FailsTls()
    {
        await using var h = await TestHost.StartAsync();
        using var http = h.NewClient(fingerprint: new string('b', 64));
        await Assert.ThrowsAsync<HttpRequestException>(() => http.GetAsync("/api/v1/info"));
    }
}

public class RestSecurityTests
{
    [Fact]
    public async Task Requests_WithoutOrWithBadToken_AreUnauthorized_AndLogged()
    {
        await using var h = await TestHost.StartAsync();
        using var http = h.NewClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await http.GetAsync("/api/v1/state")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await http.SendAsync(TestHost.Authed(HttpMethod.Get, "/api/v1/state", "bad-token", replayHeaders: false))).StatusCode);
        Assert.Equal(2, h.Log.Snapshot(LogCategory.Security).Count(e => e.Message.Contains("Nieautoryzowany")));
    }

    [Fact]
    public async Task RepeatedFailures_BlockTheAddress()
    {
        await using var h = await TestHost.StartAsync();
        var (token, _) = await h.PairAsync();
        using var http = h.NewClient();
        for (var i = 0; i < 12; i++) await http.GetAsync("/api/v1/state");
        var res = await http.SendAsync(TestHost.Authed(HttpMethod.Get, "/api/v1/state", token, replayHeaders: false));
        Assert.Equal(HttpStatusCode.TooManyRequests, res.StatusCode);
    }

    [Fact]
    public async Task Volume_Set_Works_AndReplayIsRejected()
    {
        await using var h = await TestHost.StartAsync();
        var (token, _) = await h.PairAsync();
        using var http = h.NewClient();
        var nonce = "nonce-" + Guid.NewGuid().ToString("N");
        var ok = await http.SendAsync(TestHost.Authed(HttpMethod.Post, "/api/v1/volume", token, new VolumeRequest(55, null), nonce: nonce));
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        Assert.Equal(55, h.Volume.State.Level);

        var replay = await http.SendAsync(TestHost.Authed(HttpMethod.Post, "/api/v1/volume", token, new VolumeRequest(10, null), nonce: nonce));
        Assert.Equal(HttpStatusCode.Conflict, replay.StatusCode);
        Assert.Equal(55, h.Volume.State.Level);
    }

    [Fact]
    public async Task MutatingRequest_WithoutNonce_OrStale_IsRejected()
    {
        await using var h = await TestHost.StartAsync();
        var (token, _) = await h.PairAsync();
        using var http = h.NewClient();
        var noNonce = await http.SendAsync(TestHost.Authed(HttpMethod.Post, "/api/v1/volume", token, new VolumeRequest(10, null), replayHeaders: false));
        Assert.Equal(HttpStatusCode.BadRequest, noNonce.StatusCode);
        var stale = await http.SendAsync(TestHost.Authed(HttpMethod.Post, "/api/v1/volume", token, new VolumeRequest(10, null),
            ts: DateTimeOffset.UtcNow.AddMinutes(-5).ToUnixTimeMilliseconds()));
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.Equal(30, h.Volume.State.Level);
    }

    [Theory]
    [InlineData(101)]
    [InlineData(-1)]
    public async Task Volume_OutOfRange_IsRejected(int level)
    {
        await using var h = await TestHost.StartAsync();
        var (token, _) = await h.PairAsync();
        using var http = h.NewClient();
        var res = await http.SendAsync(TestHost.Authed(HttpMethod.Post, "/api/v1/volume", token, new VolumeRequest(level, null)));
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task Media_InvalidCommand_IsRejected_AndValidIsExecuted()
    {
        await using var h = await TestHost.StartAsync();
        var (token, _) = await h.PairAsync();
        using var http = h.NewClient();
        var bad = await http.SendAsync(TestHost.Authed(HttpMethod.Post, "/api/v1/media/command", token, new MediaCommandRequest("rm -rf", null)));
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        var seekNoPos = await http.SendAsync(TestHost.Authed(HttpMethod.Post, "/api/v1/media/command", token, new MediaCommandRequest("seek", null)));
        Assert.Equal(HttpStatusCode.BadRequest, seekNoPos.StatusCode);
        var ok = await http.SendAsync(TestHost.Authed(HttpMethod.Post, "/api/v1/media/command", token, new MediaCommandRequest("next", null)));
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        Assert.Equal(["next"], h.Media.Commands);
    }

    [Fact]
    public async Task Malformed_Body_IsBadRequest_AndOversizedBodyRejected()
    {
        await using var h = await TestHost.StartAsync();
        var (token, _) = await h.PairAsync();
        using var http = h.NewClient();
        var req = TestHost.Authed(HttpMethod.Post, "/api/v1/volume", token);
        req.Content = new StringContent("{not json", System.Text.Encoding.UTF8, "application/json");
        Assert.Equal(HttpStatusCode.BadRequest, (await http.SendAsync(req)).StatusCode);

        var big = TestHost.Authed(HttpMethod.Post, "/api/v1/volume", token);
        big.Content = new StringContent("{\"level\":1,\"pad\":\"" + new string('a', 20_000) + "\"}", System.Text.Encoding.UTF8, "application/json");
        var res = await http.SendAsync(big);
        Assert.True(res.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.RequestEntityTooLarge);
        Assert.Equal(30, h.Volume.State.Level);
    }

    [Fact]
    public async Task MissingPermission_IsForbidden()
    {
        await using var h = await TestHost.StartAsync();
        var (token, id) = await h.PairAsync();
        h.Registry.SetPermissions(id, ["media"]);
        using var http = h.NewClient();
        var res = await http.SendAsync(TestHost.Authed(HttpMethod.Post, "/api/v1/volume", token, new VolumeRequest(10, null)));
        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
        Assert.Equal(30, h.Volume.State.Level);
    }

    [Fact]
    public async Task Thumbnail_IsServedWithValidId_AndNotFoundOtherwise()
    {
        await using var h = await TestHost.StartAsync();
        var (token, _) = await h.PairAsync();
        using var http = h.NewClient();
        var ok = await http.SendAsync(TestHost.Authed(HttpMethod.Get, "/api/v1/media/thumbnail/aabbccdd", token, replayHeaders: false));
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        Assert.Equal("image/png", ok.Content.Headers.ContentType!.MediaType);
        Assert.Equal(HttpStatusCode.NotFound, (await http.SendAsync(TestHost.Authed(HttpMethod.Get, "/api/v1/media/thumbnail/..%2f..%2fetc", token, replayHeaders: false))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await http.SendAsync(TestHost.Authed(HttpMethod.Get, "/api/v1/media/thumbnail/00000000", token, replayHeaders: false))).StatusCode);
    }

    [Fact]
    public async Task SelfUnpair_RevokesToken()
    {
        await using var h = await TestHost.StartAsync();
        var (token, _) = await h.PairAsync();
        using var http = h.NewClient();
        Assert.Equal(HttpStatusCode.OK, (await http.SendAsync(TestHost.Authed(HttpMethod.Delete, "/api/v1/pair", token))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await http.SendAsync(TestHost.Authed(HttpMethod.Get, "/api/v1/state", token, replayHeaders: false))).StatusCode);
    }
}

public class WebSocketTests
{
    [Fact]
    public async Task Ws_WithoutToken_IsRejected()
    {
        await using var h = await TestHost.StartAsync();
        using var ws = new ClientWebSocket();
        ws.Options.RemoteCertificateValidationCallback = (_, _, _, _) => true;
        await Assert.ThrowsAsync<WebSocketException>(() => ws.ConnectAsync(new Uri($"wss://127.0.0.1:{h.Port}/ws"), CancellationToken.None));
    }

    [Fact]
    public async Task Ws_Hello_Subscribe_Command_And_Broadcast()
    {
        await using var h = await TestHost.StartAsync();
        var (token, _) = await h.PairAsync();
        await using var c = await h.ConnectWsAsync(token);

        var hello = await c.WaitForAsync("hello");
        Assert.NotNull(hello);
        Assert.Equal(1, hello!.Value.GetProperty("data").GetProperty("protocol").GetInt32());

        await c.SendAsync(new { type = "subscribe", channels = new[] { "volume", "media", "stats" } });
        var vol = await c.WaitForAsync("volume");
        Assert.Equal(30, vol!.Value.GetProperty("data").GetProperty("level").GetInt32());
        Assert.NotNull(await c.WaitForAsync("media"));
        var stats = await c.WaitForAsync("stats");
        Assert.Equal("Test CPU", stats!.Value.GetProperty("data").GetProperty("cpu").GetProperty("name").GetString());
        var gpu = stats.Value.GetProperty("data").GetProperty("gpus")[0];
        Assert.Equal("Test GPU", gpu.GetProperty("name").GetString());
        Assert.Equal(33.3, gpu.GetProperty("usagePercent").GetDouble());
        Assert.Equal(8L << 30, gpu.GetProperty("vramTotalBytes").GetInt64());
        Assert.Equal(System.Text.Json.JsonValueKind.Null, gpu.GetProperty("fanRpm").ValueKind); // brak czujnika = null, nie 0
        var disk = stats.Value.GetProperty("data").GetProperty("disks")[0];
        Assert.Equal("C:", disk.GetProperty("name").GetString());
        Assert.Equal(System.Text.Json.JsonValueKind.Null, disk.GetProperty("temperatureC").ValueKind);
        Assert.Equal(1000, stats.Value.GetProperty("data").GetProperty("network")[0].GetProperty("downBytesPerSec").GetDouble());
        Assert.False(stats.Value.GetProperty("data").GetProperty("battery").GetProperty("hasBattery").GetBoolean());
        Assert.True(h.Sensors.Running);

        var id = "cmd-" + Guid.NewGuid().ToString("N");
        await c.SendAsync(WsClient.Cmd("volume.set", new { level = 77 }, id));
        // zmiana głośności jest rozgłaszana zanim zostanie wysłane potwierdzenie
        var changed = await c.WaitForAsync("volume");
        Assert.Equal(77, changed!.Value.GetProperty("data").GetProperty("level").GetInt32());
        var ack = await c.WaitForAsync("ack");
        Assert.True(ack!.Value.GetProperty("ok").GetBoolean());
        Assert.Equal(77, h.Volume.State.Level);

        // powtórzenie tego samego id jest odrzucane
        await c.SendAsync(WsClient.Cmd("volume.set", new { level = 5 }, id));
        var replayAck = await c.WaitForAsync("ack");
        Assert.False(replayAck!.Value.GetProperty("ok").GetBoolean());
        Assert.Equal(77, h.Volume.State.Level);

        await c.SendAsync(new { type = "ping", t = 42 });
        Assert.Equal(42, (await c.WaitForAsync("pong"))!.Value.GetProperty("t").GetInt64());

        await c.SendAsync(new { type = "latency", ms = 12 });
        await Task.Delay(200);
        Assert.Equal(12, h.Server.Clients.Single().LatencyMs);
    }

    [Fact]
    public async Task Ws_Command_WithStaleTimestamp_OrUnknownAction_IsRejected()
    {
        await using var h = await TestHost.StartAsync();
        var (token, _) = await h.PairAsync();
        await using var c = await h.ConnectWsAsync(token);
        await c.WaitForAsync("hello");
        await c.SendAsync(WsClient.Cmd("volume.set", new { level = 5 }, ts: DateTimeOffset.UtcNow.AddMinutes(-10).ToUnixTimeMilliseconds()));
        Assert.False((await c.WaitForAsync("ack"))!.Value.GetProperty("ok").GetBoolean());
        await c.SendAsync(WsClient.Cmd("system.shutdown"));
        var ack = await c.WaitForAsync("ack");
        Assert.False(ack!.Value.GetProperty("ok").GetBoolean());
        Assert.Equal("unknown_action", ack.Value.GetProperty("error").GetString());
        Assert.Equal(30, h.Volume.State.Level);
    }

    [Fact]
    public async Task Ws_MediaCommand_IsExecuted()
    {
        await using var h = await TestHost.StartAsync();
        var (token, _) = await h.PairAsync();
        await using var c = await h.ConnectWsAsync(token);
        await c.WaitForAsync("hello");
        await c.SendAsync(WsClient.Cmd("media.command", new { command = "seek", positionMs = 12000 }));
        Assert.True((await c.WaitForAsync("ack"))!.Value.GetProperty("ok").GetBoolean());
        Assert.Equal(["seek:12000"], h.Media.Commands);
    }

    [Fact]
    public async Task Sensors_RunOnlyWhileSomeoneSubscribesToStats()
    {
        await using var h = await TestHost.StartAsync();
        var (token, _) = await h.PairAsync();
        Assert.False(h.Sensors.Running);
        var c = await h.ConnectWsAsync(token);
        await c.WaitForAsync("hello");
        await c.SendAsync(new { type = "subscribe", channels = new[] { "volume" } });
        await Task.Delay(300);
        Assert.False(h.Sensors.Running);
        await c.SendAsync(new { type = "subscribe", channels = new[] { "stats" } });
        await c.WaitForAsync("stats");
        Assert.True(h.Sensors.Running);
        await c.DisposeAsync();
        for (var i = 0; i < 40 && h.Sensors.Running; i++) await Task.Delay(100);
        Assert.False(h.Sensors.Running);
    }

    [Fact]
    public async Task StatsInterval_FollowsTheFastestSubscriber_AndIsClamped()
    {
        await using var h = await TestHost.StartAsync();
        var (token, _) = await h.PairAsync("device-aaaaaaaa");
        var (token2, _) = await h.PairAsync("device-bbbbbbbb");
        var slow = await h.ConnectWsAsync(token);
        await slow.WaitForAsync("hello");
        await slow.SendAsync(new { type = "subscribe", channels = new[] { "stats" }, statsIntervalMs = 5000 });
        await slow.WaitForAsync("stats");
        Assert.Equal(5000, h.Sensors.LastInterval);

        var fast = await h.ConnectWsAsync(token2);
        await fast.WaitForAsync("hello");
        await fast.SendAsync(new { type = "subscribe", channels = new[] { "stats" }, statsIntervalMs = 1000 });
        await fast.WaitForAsync("stats");
        for (var i = 0; i < 40 && h.Sensors.LastInterval != 1000; i++) await Task.Delay(50);
        Assert.Equal(1000, h.Sensors.LastInterval); // przejście na najkrótszy interwał

        await fast.DisposeAsync();
        for (var i = 0; i < 40 && h.Sensors.LastInterval != 5000; i++) await Task.Delay(100);
        Assert.Equal(5000, h.Sensors.LastInterval); // po odejściu szybkiego klienta wraca wolniejszy

        await slow.SendAsync(new { type = "subscribe", channels = new[] { "stats" }, statsIntervalMs = 5 }); // poniżej minimum
        for (var i = 0; i < 40 && h.Sensors.LastInterval != 250; i++) await Task.Delay(100);
        Assert.Equal(250, h.Sensors.LastInterval);
        await slow.DisposeAsync();
    }

    [Fact]
    public async Task Revoking_Device_ClosesItsWebSocket()
    {
        await using var h = await TestHost.StartAsync();
        var (token, id) = await h.PairAsync();
        await using var c = await h.ConnectWsAsync(token);
        await c.WaitForAsync("hello");
        Assert.Single(h.Server.Clients);
        h.Registry.Revoke(id);
        var msg = await c.WaitForAsync("never", 3000);
        Assert.Null(msg);
        Assert.NotEqual(WebSocketState.Open, c.Socket.State);
    }

    [Fact]
    public async Task Ws_OversizedMessage_ClosesConnection()
    {
        await using var h = await TestHost.StartAsync();
        var (token, _) = await h.PairAsync();
        await using var c = await h.ConnectWsAsync(token);
        await c.WaitForAsync("hello");
        await c.SendAsync(new { type = "ping", pad = new string('a', 10_000) });
        await c.WaitForAsync("never", 3000);
        Assert.NotEqual(WebSocketState.Open, c.Socket.State);
    }
}


public class MixerTests
{
    private const string SessionId = "aaaaaaaaaaaaaaaa";

    [Fact]
    public async Task Rest_ListSetAndIcon()
    {
        await using var h = await TestHost.StartAsync();
        var (token, _) = await h.PairAsync();
        using var http = h.NewClient();

        var list = await (await http.SendAsync(TestHost.Authed(HttpMethod.Get, "/api/v1/mixer", token, replayHeaders: false)))
            .Content.ReadFromJsonAsync<MixerState>(Json.Options);
        Assert.Equal(2, list!.Sessions.Length);

        var set = await http.SendAsync(TestHost.Authed(HttpMethod.Post, "/api/v1/mixer/session", token, new MixerSetRequest(SessionId, 25, true)));
        Assert.Equal(HttpStatusCode.OK, set.StatusCode);
        var s = h.Mixer.State.Sessions.First(x => x.Id == SessionId);
        Assert.Equal((25, true), (s.Volume, s.Muted));

        var icon = await http.SendAsync(TestHost.Authed(HttpMethod.Get, "/api/v1/mixer/icon/00112233445566778899aabbccddeeff", token, replayHeaders: false));
        Assert.Equal(HttpStatusCode.OK, icon.StatusCode);
        Assert.Equal("image/png", icon.Content.Headers.ContentType!.MediaType);
        Assert.Equal(HttpStatusCode.NotFound, (await http.SendAsync(TestHost.Authed(HttpMethod.Get, "/api/v1/mixer/icon/ffffffffffffffffffffffffffffffff", token, replayHeaders: false))).StatusCode);
    }

    [Theory]
    [InlineData("zzzz", 10)]
    [InlineData("aaaaaaaaaaaaaaaa", 101)]
    [InlineData("aaaaaaaaaaaaaaaa", -1)]
    [InlineData("../../etc/passwd", 10)]
    public async Task Rest_InvalidRequests_AreRejected(string id, int level)
    {
        await using var h = await TestHost.StartAsync();
        var (token, _) = await h.PairAsync();
        using var http = h.NewClient();
        var res = await http.SendAsync(TestHost.Authed(HttpMethod.Post, "/api/v1/mixer/session", token, new MixerSetRequest(id, level, null)));
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Equal(40, h.Mixer.State.Sessions[0].Volume);
    }

    [Fact]
    public async Task Rest_UnknownSession_Is404_AndNoPermission_Is403()
    {
        await using var h = await TestHost.StartAsync();
        var (token, id) = await h.PairAsync();
        using var http = h.NewClient();
        var unknown = await http.SendAsync(TestHost.Authed(HttpMethod.Post, "/api/v1/mixer/session", token, new MixerSetRequest("cccccccccccccccc", 10, null)));
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        h.Registry.SetPermissions(id, ["media"]);
        var denied = await http.SendAsync(TestHost.Authed(HttpMethod.Post, "/api/v1/mixer/session", token, new MixerSetRequest(SessionId, 10, null)));
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await http.SendAsync(TestHost.Authed(HttpMethod.Get, "/api/v1/mixer", token, replayHeaders: false))).StatusCode);
    }

    [Fact]
    public async Task Ws_SubscribeBroadcastsAndCommandsWork_AndPollingFollowsSubscribers()
    {
        await using var h = await TestHost.StartAsync();
        var (token, _) = await h.PairAsync();
        Assert.False(h.Mixer.Running);
        var c = await h.ConnectWsAsync(token);
        await c.WaitForAsync("hello");
        await c.SendAsync(new { type = "subscribe", channels = new[] { "mixer" } });
        var first = await c.WaitForAsync("mixer");
        Assert.Equal(2, first!.Value.GetProperty("data").GetProperty("sessions").GetArrayLength());
        Assert.True(h.Mixer.Running);

        await c.SendAsync(WsClient.Cmd("mixer.set", new { sessionId = SessionId, level = 66 }));
        var changed = await c.WaitForAsync("mixer");
        Assert.Equal(66, changed!.Value.GetProperty("data").GetProperty("sessions")[0].GetProperty("volume").GetInt32());
        var ack = await c.WaitForAsync("ack");
        Assert.True(ack!.Value.GetProperty("ok").GetBoolean());

        await c.SendAsync(WsClient.Cmd("mixer.set", new { sessionId = "dddddddddddddddd", level = 1 }));
        Assert.False((await c.WaitForAsync("ack"))!.Value.GetProperty("ok").GetBoolean());
        await c.SendAsync(WsClient.Cmd("mixer.set", new { sessionId = "not-valid", level = 1 }));
        Assert.Equal("invalid_request", (await c.WaitForAsync("ack"))!.Value.GetProperty("error").GetString());

        await c.DisposeAsync();
        for (var i = 0; i < 40 && h.Mixer.Running; i++) await Task.Delay(100);
        Assert.False(h.Mixer.Running);
    }
}

public class AudioDeviceTests
{
    [Fact]
    public async Task Rest_ListAndSwitch()
    {
        await using var h = await TestHost.StartAsync();
        var (token, _) = await h.PairAsync();
        using var http = h.NewClient();

        var list = await (await http.SendAsync(TestHost.Authed(HttpMethod.Get, "/api/v1/audio/devices", token, replayHeaders: false)))
            .Content.ReadFromJsonAsync<AudioDevicesState>(Json.Options);
        Assert.Equal(2, list!.Output.Length);
        Assert.Equal("Głośniki", list.Output.Single(d => d.IsDefault).Name);

        var set = await http.SendAsync(TestHost.Authed(HttpMethod.Post, "/api/v1/audio/devices/default", token, new AudioDeviceSetRequest("output", "2222222222222222")));
        Assert.Equal(HttpStatusCode.OK, set.StatusCode);
        Assert.Equal("Słuchawki", h.AudioDevices.State.Output.Single(d => d.IsDefault).Name);

        var input = await http.SendAsync(TestHost.Authed(HttpMethod.Post, "/api/v1/audio/devices/default", token, new AudioDeviceSetRequest("input", "4444444444444444")));
        Assert.Equal(HttpStatusCode.OK, input.StatusCode);
        Assert.Equal("Mikrofon wbudowany", h.AudioDevices.State.Input.Single(d => d.IsDefault).Name);
    }

    [Theory]
    [InlineData("output", "not-hex")]
    [InlineData("speaker", "1111111111111111")]
    [InlineData("output", "../../../x")]
    [InlineData("", "")]
    public async Task Rest_InvalidRequests_AreRejected(string flow, string id)
    {
        await using var h = await TestHost.StartAsync();
        var (token, _) = await h.PairAsync();
        using var http = h.NewClient();
        var res = await http.SendAsync(TestHost.Authed(HttpMethod.Post, "/api/v1/audio/devices/default", token, new AudioDeviceSetRequest(flow, id)));
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Equal("Głośniki", h.AudioDevices.State.Output.Single(d => d.IsDefault).Name);
    }

    [Fact]
    public async Task UnknownDevice_Is404_AndPermissionIsRequired()
    {
        await using var h = await TestHost.StartAsync();
        var (token, id) = await h.PairAsync();
        using var http = h.NewClient();
        var unknown = await http.SendAsync(TestHost.Authed(HttpMethod.Post, "/api/v1/audio/devices/default", token, new AudioDeviceSetRequest("output", "9999999999999999")));
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);

        // samo uprawnienie "volume" nie wystarcza do przełączania urządzeń
        h.Registry.SetPermissions(id, ["volume", "media", "monitor"]);
        var denied = await http.SendAsync(TestHost.Authed(HttpMethod.Post, "/api/v1/audio/devices/default", token, new AudioDeviceSetRequest("output", "2222222222222222")));
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await http.SendAsync(TestHost.Authed(HttpMethod.Get, "/api/v1/audio/devices", token, replayHeaders: false))).StatusCode);
        Assert.Equal("Głośniki", h.AudioDevices.State.Output.Single(d => d.IsDefault).Name);
    }

    [Fact]
    public async Task Ws_SubscribeAndCommand_BroadcastsChange()
    {
        await using var h = await TestHost.StartAsync();
        var (token, _) = await h.PairAsync();
        await using var c = await h.ConnectWsAsync(token);
        await c.WaitForAsync("hello");
        await c.SendAsync(new { type = "subscribe", channels = new[] { "devices" } });
        var first = await c.WaitForAsync("devices");
        Assert.Equal(2, first!.Value.GetProperty("data").GetProperty("output").GetArrayLength());

        await c.SendAsync(WsClient.Cmd("audio.setDefault", new { flow = "output", deviceId = "2222222222222222" }));
        var changed = await c.WaitForAsync("devices");
        Assert.Equal("Słuchawki", changed!.Value.GetProperty("data").GetProperty("output").EnumerateArray()
            .Single(d => d.GetProperty("isDefault").GetBoolean()).GetProperty("name").GetString());
        Assert.True((await c.WaitForAsync("ack"))!.Value.GetProperty("ok").GetBoolean());

        await c.SendAsync(WsClient.Cmd("audio.setDefault", new { flow = "output", deviceId = "bad" }));
        Assert.Equal("invalid_request", (await c.WaitForAsync("ack"))!.Value.GetProperty("error").GetString());
    }
}

public class MacroEndpointTests
{
    private static async Task<(TestHost h, string token, string id)> StartWithMacrosAsync()
    {
        var h = await TestHost.StartAsync();
        var (token, id) = await h.PairAsync();
        h.Registry.SetPermissions(id, ["volume", "media", "monitor", "audiodevices", "macros"]);
        return (h, token, id);
    }

    private static HttpRequestMessage Run(string token, string buttonId, bool confirmed = false) =>
        TestHost.Authed(HttpMethod.Post, "/api/v1/macros/run", token, new HandDeck.Core.Macros.MacroRunRequest(buttonId, confirmed));

    [Fact]
    public async Task NewDevices_DoNotGetMacroPermission_ByDefault()
    {
        await using var h = await TestHost.StartAsync();
        var (token, _) = await h.PairAsync();
        using var http = h.NewClient();
        Assert.Equal(HttpStatusCode.Forbidden, (await http.SendAsync(TestHost.Authed(HttpMethod.Get, "/api/v1/macros", token, replayHeaders: false))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await http.SendAsync(Run(token, TestHost.LockButtonId))).StatusCode);
        Assert.Empty(h.MacroExecutor.Executed);
    }

    [Fact]
    public async Task Catalog_ListsButtons_WithoutLeakingActionDetails()
    {
        var (h, token, _) = await StartWithMacrosAsync();
        await using var _h = h;
        using var http = h.NewClient();
        var res = await http.SendAsync(TestHost.Authed(HttpMethod.Get, "/api/v1/macros", token, replayHeaders: false));
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var body = await res.Content.ReadAsStringAsync();
        Assert.DoesNotContain("Tajne", body);
        Assert.DoesNotContain("sekret", body);
        var catalog = System.Text.Json.JsonSerializer.Deserialize<HandDeck.Core.Macros.MacroCatalog>(body, Json.Options)!;
        var profile = Assert.Single(catalog.Profiles);
        Assert.Equal(2, profile.Buttons.Length);
        Assert.True(profile.Buttons.Single(b => b.Id == TestHost.ShutdownButtonId).Dangerous);
        Assert.True(profile.Buttons.Single(b => b.Id == TestHost.ShutdownButtonId).RequireConfirmation);
        Assert.Single(profile.Folders[0].Buttons);
    }

    [Fact]
    public async Task Run_ExecutesMacro_AndRequiresConfirmationForDangerousOnes()
    {
        var (h, token, _) = await StartWithMacrosAsync();
        await using var _h = h;
        using var http = h.NewClient();

        var ok = await http.SendAsync(Run(token, TestHost.LockButtonId));
        Assert.Equal(HttpStatusCode.Accepted, ok.StatusCode);
        for (var i = 0; i < 40 && h.MacroExecutor.Executed.Count < 1; i++) await Task.Delay(50);
        Assert.Equal(["lock"], h.MacroExecutor.Executed.ToArray());

        var denied = await http.SendAsync(Run(token, TestHost.ShutdownButtonId, confirmed: false));
        Assert.Equal(HttpStatusCode.Conflict, denied.StatusCode);
        Assert.Contains("confirmation_required", await denied.Content.ReadAsStringAsync());
        await Task.Delay(200);
        Assert.DoesNotContain("shutdown", h.MacroExecutor.Executed.ToArray());

        var confirmed = await http.SendAsync(Run(token, TestHost.ShutdownButtonId, confirmed: true));
        Assert.Equal(HttpStatusCode.Accepted, confirmed.StatusCode);
        for (var i = 0; i < 40 && !h.MacroExecutor.Executed.Contains("shutdown"); i++) await Task.Delay(50);
        Assert.Contains("shutdown", h.MacroExecutor.Executed.ToArray());
    }

    [Theory]
    [InlineData("../../x")]
    [InlineData("ZZZZ")]
    [InlineData("")]
    [InlineData("1111111111111111111111111111111g")]
    public async Task Run_InvalidId_IsBadRequest(string id)
    {
        var (h, token, _) = await StartWithMacrosAsync();
        await using var _h = h;
        using var http = h.NewClient();
        Assert.Equal(HttpStatusCode.BadRequest, (await http.SendAsync(Run(token, id))).StatusCode);
        Assert.Empty(h.MacroExecutor.Executed);
    }

    [Fact]
    public async Task Run_UnknownId_Is404_AndRateLimitApplies()
    {
        var (h, token, _) = await StartWithMacrosAsync();
        await using var _h = h;
        using var http = h.NewClient();
        Assert.Equal(HttpStatusCode.NotFound, (await http.SendAsync(Run(token, "44444444444444444444444444444444"))).StatusCode);

        // limit: 20 uruchomień/min na urządzenie (jedno już zużyte powyżej)
        HttpStatusCode last = 0;
        for (var i = 0; i < 25; i++) last = (await http.SendAsync(Run(token, TestHost.LockButtonId))).StatusCode;
        Assert.Equal(HttpStatusCode.TooManyRequests, last);
    }

    [Fact]
    public async Task Run_ReplayedRequest_IsRejected()
    {
        var (h, token, _) = await StartWithMacrosAsync();
        await using var _h = h;
        using var http = h.NewClient();
        var nonce = "nonce-" + Guid.NewGuid().ToString("N");
        var body = new HandDeck.Core.Macros.MacroRunRequest(TestHost.LockButtonId, false);
        Assert.Equal(HttpStatusCode.Accepted, (await http.SendAsync(TestHost.Authed(HttpMethod.Post, "/api/v1/macros/run", token, body, nonce: nonce))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await http.SendAsync(TestHost.Authed(HttpMethod.Post, "/api/v1/macros/run", token, body, nonce: nonce))).StatusCode);
    }

    [Fact]
    public async Task CustomIcon_IsServed_OnlyWithPermission()
    {
        var (h, token, id) = await StartWithMacrosAsync();
        await using var _h = h;
        var png = new byte[40];
        new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }.CopyTo(png, 0);
        System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(png.AsSpan(16), 32);
        System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(png.AsSpan(20), 32);
        var iconId = h.Macros.ImportIcon(png)!;
        using var http = h.NewClient();
        var ok = await http.SendAsync(TestHost.Authed(HttpMethod.Get, "/api/v1/macros/icon/" + iconId, token, replayHeaders: false));
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        Assert.Equal("image/png", ok.Content.Headers.ContentType!.MediaType);
        Assert.Equal(HttpStatusCode.NotFound, (await http.SendAsync(TestHost.Authed(HttpMethod.Get, "/api/v1/macros/icon/" + new string('f', 32), token, replayHeaders: false))).StatusCode);
        h.Registry.SetPermissions(id, ["volume"]);
        Assert.Equal(HttpStatusCode.Forbidden, (await http.SendAsync(TestHost.Authed(HttpMethod.Get, "/api/v1/macros/icon/" + iconId, token, replayHeaders: false))).StatusCode);
    }

    [Fact]
    public async Task Ws_SubscribeReceivesCatalog_AndChangesAreBroadcast()
    {
        var (h, token, _) = await StartWithMacrosAsync();
        await using var _h = h;
        await using var c = await h.ConnectWsAsync(token);
        await c.WaitForAsync("hello");
        await c.SendAsync(new { type = "subscribe", channels = new[] { "macros" } });
        var first = await c.WaitForAsync("macros");
        Assert.Equal(1, first!.Value.GetProperty("data").GetProperty("profiles").GetArrayLength());

        h.Macros.Library.Profiles[0].Name = "Zmieniony";
        h.Macros.Save();
        var changed = await c.WaitForAsync("macros");
        Assert.Equal("Zmieniony", changed!.Value.GetProperty("data").GetProperty("profiles")[0].GetProperty("name").GetString());
    }

    [Fact]
    public async Task Macros_DisabledSwitch_BlocksExecution()
    {
        // osobny host z wyłącznikiem awaryjnym
        var exec = new RecordingExecutor();
        var svc = new HandDeck.Core.Macros.MacroService(new HandDeck.Core.Macros.MacroStore(null, null), exec, new HandDeck.Core.Logging.ActivityLog(), () => false);
        svc.Library.Profiles.Add(new HandDeck.Core.Macros.MacroProfile { Name = "P", Buttons = [new() { Id = TestHost.LockButtonId, Name = "L", Actions = [new() { Type = "lock" }] }] });
        Assert.Equal(HandDeck.Core.Macros.MacroRunStatus.Disabled, (await svc.RunAsync(TestHost.LockButtonId, true, "x")).Status);
        Assert.Empty(exec.Executed);
    }
}


