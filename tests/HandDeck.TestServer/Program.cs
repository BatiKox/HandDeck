// Narzędzie deweloperskie: uruchamia prawdziwy serwer HandDeck (loopback, atrapy usług systemowych) dla testów
// międzyplatformowych klienta Android (JVM). Wypisuje jedną linię JSON i działa do zamknięcia stdin / "quit".
// Kod parowania jest jednorazowy – po każdym użyciu serwer wystawia nowy i zapisuje go w pliku "codeFile".
using System.Text.Json;
using HandDeck.TestSupport;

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

string? line;
while ((line = await Console.In.ReadLineAsync()) is not null && line != "quit") { }
File.Delete(codeFile);
