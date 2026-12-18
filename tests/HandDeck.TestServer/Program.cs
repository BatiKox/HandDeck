// Narzędzie deweloperskie: uruchamia prawdziwy serwer HandDeck (loopback, atrapy usług systemowych) dla testów
// międzyplatformowych klienta Android (JVM). Wypisuje jedną linię JSON i działa do zamknięcia stdin / "quit".
// Kod parowania jest jednorazowy – po każdym użyciu serwer wystawia nowy i zapisuje go w pliku "codeFile".
using System.Text.Json;
using HandDeck.TestSupport;
using HandDeck.Core.Dashboard;

await using var host = await TestHost.StartAsync();
var codeFile = Path.Combine(Path.GetTempPath(), $"handdeck-test-code-{Environment.ProcessId}.txt");

void Publish()
{
    if (!host.Pairing.IsActive) { host.Pairing.Issue(); return; }
    File.WriteAllText(codeFile, host.Pairing.Current!.Code);
}

// Narzędzie testowe: nowo sparowane urządzenia dostają dodatkowo uprawnienie "macros" (domyślnie jest ono wyłączone – to sprawdzają testy integracyjne).
var granting = false;
host.Registry.Changed += () =>
{
    if (granting) return;
    granting = true;
    try { foreach (var d in host.Registry.List().Where(d => !d.Permissions.Contains("macros"))) host.Registry.SetPermissions(d.Id, [.. d.Permissions, "macros"]); }
    finally { granting = false; }
};

host.Pairing.OfferChanged += Publish;
host.Pairing.Issue();

Console.WriteLine(JsonSerializer.Serialize(new
{
    port = host.Port,
    fingerprint = host.Cert.Fingerprint,
    serverId = "test-server-id",
    codeFile,
}));
await Console.Out.FlushAsync();

// publikuje atrapy czujników, aby klient mógł odebrać statystyki
_ = Task.Run(async () => { while (true) { await Task.Delay(500); host.Sensors.Publish(); } });

// Only the dedicated test device receives a synthetic exchange.
var exercised = new System.Collections.Concurrent.ConcurrentDictionary<string, bool>();
host.Server.ClientsChanged += () =>
{
    foreach (var c in host.Server.Clients.Where(x => x.DeviceName == "JVM dashboard"))
        if (exercised.TryAdd(c.DeviceId, true)) _ = Exercise(c.DeviceId);
};
async Task Exercise(string id)
{
    try
    {
        var file = new LayoutFile { Profile = new() { Name = "Pulpit testowy" } };
        file.Profile.Portrait.Pages[0].Widgets.Add(new Tile { Type = "cpu", W = 4, H = 3 });
        if ((await host.Server.Layouts.StartAsync(id, "add", file)).Status != "ok") return;
        var reply = await host.Server.Layouts.StartAsync(id, "pull", null);
        if (reply.File?.Profile.Name == "Pulpit testowy")
            await host.Server.Layouts.StartAsync(id, "replace", reply.File);
    }
    catch (Exception ex) when (ex is TaskCanceledException or TimeoutException) { }
}

string? line;
while ((line = await Console.In.ReadLineAsync()) is not null && line != "quit") { }
File.Delete(codeFile);
