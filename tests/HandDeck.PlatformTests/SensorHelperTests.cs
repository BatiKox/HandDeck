using System.Security.Principal;
using HandDeck.Core.Protocol;
using HandDeck.Core.Services;
using HandDeck.Platform;

namespace HandDeck.PlatformTests;

/// <summary>Protokół potoku pomocnika czujników (bez podnoszenia uprawnień – testowany w jednym procesie).</summary>
public class SensorHelperTests
{
    private sealed class FakeSensors : ISensorService
    {
        public readonly List<string> Calls = [];
        public StatsSnapshot? Latest { get; private set; }
        public event Action<StatsSnapshot>? Updated;
        public void Start(int intervalMs)
        {
            lock (Calls) Calls.Add("start:" + intervalMs);
            Latest = new StatsSnapshot(42, new CpuStats("Fake CPU", 12.5, 55, 3600, 40, [10, 15]), new RamStats(16, 8, 8, 50), 7);
            Updated?.Invoke(Latest);
        }
        public void Stop() { lock (Calls) Calls.Add("stop"); }
        public List<string> Snapshot() { lock (Calls) return [.. Calls]; }
        public void Dispose() { }
    }

    private static string NewPipe() => SensorHelperServer.PipePrefix + Guid.NewGuid().ToString("N");

    private static string MySid => WindowsIdentity.GetCurrent().User!.Value;

    private static async Task Within(Task task, int ms = 5000)
    {
        if (await Task.WhenAny(task, Task.Delay(ms)) != task) throw new TimeoutException();
        await task;
    }

    private static async Task<T> Within<T>(Task<T> task, int ms = 5000)
    {
        if (await Task.WhenAny(task, Task.Delay(ms)) != task) throw new TimeoutException();
        return await task;
    }

    [Fact]
    public async Task Client_ReceivesSnapshots_AndControlsLifecycle()
    {
        var pipe = NewPipe();
        var sensors = new FakeSensors();
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var server = SensorHelperServer.RunAsync(pipe, Environment.ProcessId, MySid, () => sensors, cts.Token);

        using var client = await Within(SensorHelperClient.ConnectAsync(pipe, Environment.ProcessId, TimeSpan.FromSeconds(5), cts.Token));
        Assert.NotNull(client);
        var got = new TaskCompletionSource<StatsSnapshot>();
        client!.Updated += s => got.TrySetResult(s);
        client.Start(500);
        var snap = await Within(got.Task);
        Assert.Equal("Fake CPU", snap.Cpu.Name);
        Assert.Equal(55, snap.Cpu.TemperatureC);
        Assert.Contains("start:500", sensors.Snapshot());

        client.Stop();
        client.Quit();
        await Within(server);
        Assert.Contains("stop", sensors.Snapshot());
    }

    [Fact]
    public async Task InvalidCommands_AreIgnored()
    {
        var pipe = NewPipe();
        var sensors = new FakeSensors();
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var server = SensorHelperServer.RunAsync(pipe, Environment.ProcessId, MySid, () => sensors, cts.Token);
        using var client = await Within(SensorHelperClient.ConnectAsync(pipe, Environment.ProcessId, TimeSpan.FromSeconds(5), cts.Token));

        // surowe, niepoprawne polecenia przez ten sam potok
        var field = typeof(SensorHelperClient).GetMethod("Send", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        foreach (var cmd in new[] { "start 5", "start abc", "start 999999", "format c:", "start 500 extra", new string('x', 100) })
            field.Invoke(client, [cmd]);
        await Task.Delay(300);
        Assert.DoesNotContain(sensors.Snapshot(), c => c.StartsWith("start:"));

        client!.Quit();
        await Within(server);
    }

    [Fact]
    public async Task Server_RejectsClientWithUnexpectedPid()
    {
        var pipe = NewPipe();
        var sensors = new FakeSensors();
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        // serwer oczekuje klienta o innym PID niż bieżący proces
        var server = SensorHelperServer.RunAsync(pipe, Environment.ProcessId + 1, MySid, () => sensors, cts.Token);
        using var client = await Within(SensorHelperClient.ConnectAsync(pipe, Environment.ProcessId, TimeSpan.FromSeconds(5), cts.Token));
        await Within(server); // serwer kończy pracę bez obsługi polecenia
        client?.Start(500);
        await Task.Delay(300);
        Assert.Empty(sensors.Snapshot());
    }

    [Fact]
    public async Task Client_RejectsPipeServedByUnexpectedProcess()
    {
        var pipe = NewPipe();
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var server = SensorHelperServer.RunAsync(pipe, Environment.ProcessId, MySid, () => new FakeSensors(), cts.Token);
        // klient oczekuje, że serwerem potoku jest inny proces (np. podstawiony potok)
        var client = await Within(SensorHelperClient.ConnectAsync(pipe, Environment.ProcessId + 1, TimeSpan.FromSeconds(5), cts.Token));
        Assert.Null(client);
        cts.Cancel();
        try { await server; } catch (OperationCanceledException) { }
    }

    [Fact]
    public async Task Client_WithoutKnownPid_VerifiesServerByImagePath()
    {
        var pipe = NewPipe();
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var server = SensorHelperServer.RunAsync(pipe, Environment.ProcessId, MySid, () => new FakeSensors(), cts.Token);
        using var ok = await Within(SensorHelperClient.ConnectAsync(pipe, null, TimeSpan.FromSeconds(5), cts.Token, Environment.ProcessPath));
        Assert.NotNull(ok);
        ok!.Quit();
        await Within(server);

        var pipe2 = NewPipe();
        var server2 = SensorHelperServer.RunAsync(pipe2, Environment.ProcessId, MySid, () => new FakeSensors(), cts.Token);
        var bad = await Within(SensorHelperClient.ConnectAsync(pipe2, null, TimeSpan.FromSeconds(5), cts.Token, @"C:\Windows\System32\notepad.exe"));
        Assert.Null(bad);
        cts.Cancel();
        try { await server2; } catch (OperationCanceledException) { }
    }

    [Fact]
    public async Task Adaptive_FallsBackToUnprivilegedSensors_WhenHelperDisabled()
    {
        var inner = new FakeSensors();
        using var adaptive = new AdaptiveSensorService(inner, () => false);
        var got = new TaskCompletionSource<StatsSnapshot>();
        adaptive.Updated += s => got.TrySetResult(s);
        adaptive.Start(1000);
        var snap = await Within(got.Task);
        Assert.Equal("Fake CPU", snap.Cpu.Name);
        Assert.Equal(HelperState.Inactive, adaptive.State);
        adaptive.Stop();
        Assert.Contains("stop", inner.Snapshot());
    }
}
