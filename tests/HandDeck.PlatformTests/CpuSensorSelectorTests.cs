using HandDeck.Platform;
using LibreHardwareMonitor.Hardware;

namespace HandDeck.PlatformTests;

public class CpuSensorSelectorTests
{
    private static SensorReading R(SensorType t, string n, float? v) => new(t, n, v);

    [Fact]
    public void AmdRyzen_NamingIsRecognized()
    {
        var s = CpuSensorSelector.Select("AMD Ryzen 7 5800X",
        [
            R(SensorType.Load, "CPU Total", 12.34f),
            R(SensorType.Load, "CPU Core #2", 20f), R(SensorType.Load, "CPU Core #1", 10f),
            R(SensorType.Clock, "Core #1", 4400f), R(SensorType.Clock, "Core #2", 4600f), R(SensorType.Clock, "Bus Speed", 100f),
            R(SensorType.Clock, "Core #1 (Effective)", 900f), R(SensorType.Clock, "Cores (Average Effective)", 900f),
            R(SensorType.Temperature, "Core (Tctl/Tdie)", 52.5f), R(SensorType.Temperature, "CCD1 (Tdie)", 48f),
            R(SensorType.Power, "Package", 61.2f), R(SensorType.Power, "Core #1 (SMU)", 5f),
        ]);
        Assert.Equal(12.3, s.UsagePercent);
        Assert.Equal(52.5, s.TemperatureC);
        Assert.Equal(4500, s.ClockMhz); // średnia z rdzeni, bez "Bus Speed"
        Assert.Equal(61.2, s.PowerW);
        Assert.Equal([10, 20], s.CoreUsage);
    }

    [Fact]
    public void Amd_FallsBackToEffectiveAverage_WhenCoreClocksMissing()
    {
        var s = CpuSensorSelector.Select("AMD",
        [
            R(SensorType.Clock, "Core #1", null), R(SensorType.Clock, "Core #1 (Effective)", 800f),
            R(SensorType.Clock, "Cores (Average Effective)", 850f),
        ]);
        Assert.Equal(850, s.ClockMhz);
    }

    [Fact]
    public void Intel_NamingIsRecognized()
    {
        var s = CpuSensorSelector.Select("Intel Core i7",
        [
            R(SensorType.Load, "CPU Total", 5f), R(SensorType.Load, "CPU Core #1", 4f),
            R(SensorType.Clock, "CPU Core #1", 3000f), R(SensorType.Clock, "CPU Core #2", 3200f),
            R(SensorType.Temperature, "CPU Package", 41f),
            R(SensorType.Power, "CPU Package", 18.5f), R(SensorType.Power, "CPU Cores", 12f),
        ]);
        Assert.Equal(41, s.TemperatureC);
        Assert.Equal(3100, s.ClockMhz);
        Assert.Equal(18.5, s.PowerW);
    }

    [Fact]
    public void MissingOrInvalidReadings_AreNull_NotFabricated()
    {
        var s = CpuSensorSelector.Select("CPU",
        [
            R(SensorType.Load, "CPU Total", 1f),
            R(SensorType.Clock, "Core #1", null), R(SensorType.Clock, "Core #2", 0f),
            R(SensorType.Temperature, "Core (Tctl/Tdie)", 0f),
            R(SensorType.Power, "Package", 0f),
        ]);
        Assert.Null(s.ClockMhz);
        Assert.Null(s.TemperatureC);
        Assert.Null(s.PowerW);
    }
}
