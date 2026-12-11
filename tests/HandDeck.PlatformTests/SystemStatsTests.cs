using HandDeck.Platform;

namespace HandDeck.PlatformTests;

public class SystemStatsTests
{
    [Fact]
    public void Battery_Desktop_HasNoBattery()
    {
        var b = StatsMath.Battery(ac: 1, flag: 128, percent: 255, lifeSeconds: -1);
        Assert.False(b.HasBattery);
        Assert.Null(b.Percent);
        Assert.Null(b.IsCharging);
        Assert.True(b.IsPluggedIn);
    }

    [Fact]
    public void Battery_OnBattery_ReportsPercentAndRemainingTime()
    {
        var b = StatsMath.Battery(ac: 0, flag: 2 /* niski */, percent: 37, lifeSeconds: 5400);
        Assert.True(b.HasBattery);
        Assert.Equal(37, b.Percent);
        Assert.False(b.IsCharging);
        Assert.False(b.IsPluggedIn);
        Assert.Equal(90, b.RemainingMinutes);
    }

    [Fact]
    public void Battery_Charging_HasNoRemainingTime()
    {
        var b = StatsMath.Battery(ac: 1, flag: 8 | 1, percent: 80, lifeSeconds: -1);
        Assert.True(b.HasBattery);
        Assert.True(b.IsCharging);
        Assert.True(b.IsPluggedIn);
        Assert.Null(b.RemainingMinutes);
    }

    [Fact]
    public void Battery_PluggedInNotCharging_AndUnknownValues()
    {
        var full = StatsMath.Battery(ac: 1, flag: 1, percent: 100, lifeSeconds: -1);
        Assert.False(full.IsCharging);
        Assert.Equal(100, full.Percent);
        Assert.Null(full.RemainingMinutes);
        var unknown = StatsMath.Battery(ac: 255, flag: 1, percent: 255, lifeSeconds: -1);
        Assert.Null(unknown.Percent);
        Assert.Null(unknown.IsPluggedIn);
    }

    [Theory]
    [InlineData(1000L, 3000L, 2.0, 1000.0)]
    [InlineData(0L, 0L, 1.0, 0.0)]
    public void Rate_ComputesBytesPerSecond(long prev, long cur, double elapsed, double expected) =>
        Assert.Equal(expected, StatsMath.Rate(prev, cur, elapsed));

    [Fact]
    public void Rate_IsNull_ForCounterResetOrNoElapsedTime()
    {
        Assert.Null(StatsMath.Rate(5000, 100, 1.0));  // licznik się zresetował
        Assert.Null(StatsMath.Rate(0, 100, 0.0));
    }

    [Theory]
    [InlineData("NVMe", "Lexar SSD NM710 1TB", "Lexar SSD NM710 1TB")]
    [InlineData("ATA", "ADATA LEGEND 840", "ADATA LEGEND 840")]
    [InlineData("Samsung", "SSD 980 PRO", "Samsung SSD 980 PRO")]
    [InlineData("Samsung", "Samsung SSD 970", "Samsung SSD 970")]
    [InlineData("", "", null)]
    public void Model_CombinesVendorAndProduct(string vendor, string product, string? expected) =>
        Assert.Equal(expected, StatsMath.Model(vendor, product));

    [Theory]
    [InlineData("Ethernet-WFP Native MAC Layer LightWeight Filter-0000", "x", true)]
    [InlineData("Ethernet-Npcap Packet Driver (NPCAP)-0000", "x", true)]
    [InlineData("Ethernet-QoS Packet Scheduler-0000", "x", true)]
    [InlineData("Ethernet", "Realtek PCIe GbE Family Controller", false)]
    [InlineData("Wi-Fi", "Intel(R) Wi-Fi 6 AX201 160MHz", false)]
    [InlineData("vEthernet (Default Switch)", "Hyper-V Virtual Ethernet Adapter", false)]
    public void PseudoInterfaces_AreFilteredOut(string name, string description, bool pseudo) =>
        Assert.Equal(pseudo, StatsMath.IsPseudoInterface(name, description));

    [Fact]
    public void StorageTemperatures_MatchByLetter_OrUniqueModel()
    {
        var t = new StorageTemperatures(new Dictionary<string, double> { ["C:"] = 40 },
            [("ADATA LEGEND 840", 45), ("Lexar SSD NM710 1TB", 50), ("Twin SSD", 30), ("Twin SSD", 31)]);
        Assert.Equal(40, t.For("C:", "cokolwiek"));                 // po literze
        Assert.Equal(50, t.For("E:", "Lexar SSD NM710 1TB"));       // po jednoznacznym modelu
        Assert.Null(t.For("X:", "Twin SSD"));                       // niejednoznaczne = niedostępne
        Assert.Null(t.For("Y:", null));
        Assert.Null(t.For("Z:", "Nieznany dysk"));
    }

    [Fact]
    public void Reader_ReturnsRealVolumes_AndSpeedsAfterBaseline()
    {
        using var reader = new SystemStatsReader();
        reader.Reset();
        Thread.Sleep(600);
        var (disks, network, battery) = reader.Read(null);
        Assert.NotEmpty(disks);
        Assert.All(disks, d =>
        {
            Assert.EndsWith(":", d.Name);
            Assert.True(d.TotalBytes > 0);
            Assert.True(d.FreeBytes <= d.TotalBytes);
            Assert.Null(d.TemperatureC); // bez temperatur z czujników – brak wartości zmyślonych
        });
        Assert.DoesNotContain(network, n => n.Name.Contains("WFP", StringComparison.OrdinalIgnoreCase));
        Assert.All(network, n => Assert.True(n.DownBytesPerSec is null or >= 0));
        Assert.NotNull(battery);
    }
}
