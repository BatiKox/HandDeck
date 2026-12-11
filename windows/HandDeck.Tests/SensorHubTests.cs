using HandDeck.Core.Protocol;
using HandDeck.Core.Services;

namespace HandDeck.Tests;

public class SensorHubTests
{
    private sealed class Inner : ISensorService
    {
        public readonly List<string> Calls = [];
        public StatsSnapshot? Latest { get; set; }
        public event Action<StatsSnapshot>? Updated;
        public void Start(int intervalMs) => Calls.Add("start:" + intervalMs);
        public void Stop() => Calls.Add("stop");
        public void Raise(StatsSnapshot s) => Updated?.Invoke(s);
        public void Dispose() { }
    }

    private static StatsSnapshot Snap() => new(1, new CpuStats("c", 1, null, null, null, []), new RamStats(1, 1, 0, 100), 1);

    [Fact]
    public void RunsOnlyWhileSomeLeaseIsActive_WithShortestInterval()
    {
        var inner = new Inner();
        using var hub = new SensorHub(inner);
        var a = hub.CreateLease();
        var b = hub.CreateLease();
        Assert.False(hub.IsRunning);
        a.Start(2000);
        Assert.Equal(["start:2000"], inner.Calls);
        b.Start(500);
        Assert.Equal(["start:2000", "stop", "start:500"], inner.Calls);
        b.Stop();
        Assert.Equal(["start:2000", "stop", "start:500", "stop", "start:2000"], inner.Calls);
        a.Stop();
        Assert.False(hub.IsRunning);
        Assert.Equal("stop", inner.Calls[^1]);
    }

    [Fact]
    public void UpdatesAreDeliveredOnlyToActiveLeases()
    {
        var inner = new Inner();
        using var hub = new SensorHub(inner);
        var a = hub.CreateLease();
        var b = hub.CreateLease();
        int ca = 0, cb = 0;
        a.Updated += _ => ca++;
        b.Updated += _ => cb++;
        a.Start(1000);
        inner.Raise(Snap());
        Assert.Equal((1, 0), (ca, cb));
    }
}
