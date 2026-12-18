using System.Net;
using HandDeck.Core.Dashboard;
using HandDeck.Server;
using HandDeck.TestSupport;

namespace HandDeck.IntegrationTests;

public class LayoutTests
{
    [Fact]
    public async Task OnlyRequestedDeviceCanCompleteOnce()
    {
        await using var h = await TestHost.StartAsync();
        var (token, device) = await h.PairAsync();
        var (other, _) = await h.PairAsync("phone-second");
        using var http = h.NewClient();
        var pending = h.Server.Layouts.StartAsync(device, "pull", null);
        var id = h.Server.Layouts.Peek(device)!.Id;
        var path = "/api/v1/dashboard/" + id;
        Assert.Equal(HttpStatusCode.NotFound, (await http.SendAsync(TestHost.Authed(HttpMethod.Get, path, other))).StatusCode);
        var file = LayoutLibrary.Templates(true).First();
        for (int i = 0; i < 6; i++) file.Profile.Portrait.Pages.Add(file.Copy().Profile.Portrait.Pages.First());
        foreach (var page in file.Profile.Portrait.Pages)
            foreach (var tile in page.Widgets) tile.Options["note"] = new string('a', 150);
        Assert.True(file.Encode().Length > 8192);
        var reply = new LayoutReply(id, "ok", file);
        Assert.Equal(HttpStatusCode.OK, (await http.SendAsync(TestHost.Authed(HttpMethod.Post, path, token, reply))).StatusCode);
        Assert.Equal(file.Encode(), (await pending).File!.Encode());
        Assert.Equal(HttpStatusCode.Conflict, (await http.SendAsync(TestHost.Authed(HttpMethod.Post, path, token, reply))).StatusCode);
    }

    [Fact]
    public async Task DisconnectCancelsPendingRequest()
    {
        var exchange = new LayoutExchange();
        var task = exchange.StartAsync("device", "pull", null);
        var request = exchange.Peek("device")!;
        Assert.False(exchange.Complete("device", new(request.Id, "ok")));
        exchange.Disconnect("device");
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task);
        Assert.Null(exchange.Peek("device"));
    }
}
