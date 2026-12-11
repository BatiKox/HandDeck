using HandDeck.Platform;
using LibreHardwareMonitor.Hardware;

namespace HandDeck.PlatformTests;

public class GpuSensorSelectorTests
{
    private static SensorReading R(SensorType t, string n, float? v) => new(t, n, v);

    [Fact]
    public void Amd_RealSensorNames_AreRecognized()
    {
        // nazwy i wartości z odczytu AMD Radeon RX 6600
        var g = GpuSensorSelector.Select("AMD Radeon RX 6600",
        [
            R(SensorType.Power, "GPU Package", 18f), R(SensorType.Voltage, "GPU Core", 0.66f),
            R(SensorType.Clock, "GPU Core", 6f), R(SensorType.Clock, "GPU Memory", 1740f),
            R(SensorType.Temperature, "GPU Core", 57f), R(SensorType.Temperature, "GPU Hot Spot", 61f),
            R(SensorType.Load, "D3D 3D", 1.66f), R(SensorType.Load, "GPU Core", 0f), R(SensorType.Load, "GPU Memory", 0f),
            R(SensorType.Fan, "GPU Fan", 1488f),
            R(SensorType.SmallData, "D3D Dedicated Memory Total", 8147.22f), R(SensorType.SmallData, "D3D Dedicated Memory Used", 6486.55f),
            R(SensorType.SmallData, "D3D Shared Memory Used", 763f), R(SensorType.SmallData, "D3D Shared Memory Total", 16345f),
            R(SensorType.SmallData, "GPU Memory Total", 8176f), R(SensorType.SmallData, "GPU Memory Used", 6486f),
        ]);
        Assert.Equal("AMD Radeon RX 6600", g.Name);
        Assert.Equal(1.7, g.UsagePercent); // max(GPU Core, D3D 3D)
        Assert.Equal(57, g.TemperatureC);
        Assert.Equal(6, g.ClockMhz);
        Assert.Equal(1740, g.MemoryClockMhz);
        Assert.Equal(18, g.PowerW);
        Assert.Equal(1488, g.FanRpm);
        Assert.Equal(6486L * 1024 * 1024, g.VramUsedBytes);
        Assert.Equal(8176L * 1024 * 1024, g.VramTotalBytes); // dedykowana, nie współdzielona
    }

    [Fact]
    public void Nvidia_Naming_IsRecognized()
    {
        var g = GpuSensorSelector.Select("NVIDIA GeForce RTX 4070",
        [
            R(SensorType.Load, "GPU Core", 73.5f), R(SensorType.Load, "GPU Memory Controller", 20f),
            R(SensorType.Temperature, "GPU Core", 66f), R(SensorType.Clock, "GPU Core", 2475f), R(SensorType.Clock, "GPU Memory", 10500f),
            R(SensorType.Power, "GPU Package", 180.34f),
            R(SensorType.SmallData, "GPU Memory Used", 4096f), R(SensorType.SmallData, "GPU Memory Free", 8192f), R(SensorType.SmallData, "GPU Memory Total", 12288f),
            R(SensorType.Fan, "GPU Fan", 1650f),
        ]);
        Assert.Equal(73.5, g.UsagePercent);
        Assert.Equal(2475, g.ClockMhz);
        Assert.Equal(180.3, g.PowerW);
        Assert.Equal(12288L * 1024 * 1024, g.VramTotalBytes);
    }

    [Fact]
    public void TotalIsDerivedFromUsedPlusFree_WhenMissing()
    {
        var g = GpuSensorSelector.Select("GPU", [R(SensorType.SmallData, "GPU Memory Used", 1000f), R(SensorType.SmallData, "GPU Memory Free", 3000f)]);
        Assert.Equal(4000L * 1024 * 1024, g.VramTotalBytes);
        Assert.Equal(1000L * 1024 * 1024, g.VramUsedBytes);
    }

    [Fact]
    public void IntegratedGpu_WithOnlySharedMemory_HasNoVram_AndMissingSensorsAreNull()
    {
        var g = GpuSensorSelector.Select("Intel UHD Graphics",
        [
            R(SensorType.Load, "D3D 3D", 12f),
            R(SensorType.SmallData, "D3D Shared Memory Used", 500f), R(SensorType.SmallData, "D3D Shared Memory Total", 8000f),
            R(SensorType.Temperature, "GPU Core", 0f), R(SensorType.Power, "GPU Package", 0f),
        ]);
        Assert.Equal(12, g.UsagePercent);
        Assert.Null(g.VramTotalBytes);
        Assert.Null(g.VramUsedBytes);
        Assert.Null(g.TemperatureC); // 0 °C = brak odczytu
        Assert.Null(g.PowerW);       // 0 W = brak odczytu
        Assert.Null(g.ClockMhz);
        Assert.Null(g.FanRpm);
    }

    [Fact]
    public void InvalidValues_AreRejected()
    {
        var g = GpuSensorSelector.Select("GPU",
        [
            R(SensorType.Load, "GPU Core", float.NaN), R(SensorType.Temperature, "GPU Core", 500f), R(SensorType.Clock, "GPU Core", null),
            R(SensorType.SmallData, "GPU Memory Used", 9000f), R(SensorType.SmallData, "GPU Memory Total", 8000f),
        ]);
        Assert.Null(g.UsagePercent);
        Assert.Null(g.TemperatureC);
        Assert.Null(g.ClockMhz);
        Assert.Equal(g.VramTotalBytes, g.VramUsedBytes); // użycie nie przekracza całości
    }
}
