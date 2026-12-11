using HandDeck.Core.Protocol;
using LibreHardwareMonitor.Hardware;

namespace HandDeck.Platform;

/// <summary>
/// Wybór czujników GPU niezależny od producenta (NVIDIA, AMD, Intel). Przykłady nazw z LibreHardwareMonitor (AMD RX 6600):
/// Load „GPU Core”, „D3D 3D”; Temperature „GPU Core”; Clock „GPU Core”, „GPU Memory”; Power „GPU Package”;
/// SmallData (MB) „GPU Memory Used/Total”, „D3D Dedicated Memory Used/Total”; Fan „GPU Fan”.
/// Brak czujnika = null („Niedostępne”), nigdy wartość zmyślona.
/// </summary>
public static class GpuSensorSelector
{
    private const double MegabyteToBytes = 1024 * 1024;

    private static bool Valid(float? v) => v is { } f && !float.IsNaN(f) && !float.IsInfinity(f);

    public static GpuStats Select(string name, IEnumerable<SensorReading> sensors)
    {
        var all = sensors.ToList();

        double? Value(SensorType type, params string[] names)
        {
            foreach (var n in names)
                foreach (var s in all)
                    if (s.Type == type && Valid(s.Value) && string.Equals(s.Name, n, StringComparison.OrdinalIgnoreCase))
                        return s.Value!.Value;
            return null;
        }

        // Użycie: największe z „GPU Core” i „D3D 3D” (sterowniki raportują je niezależnie; Menedżer zadań używa silników D3D).
        var loads = new[] { Value(SensorType.Load, "GPU Core"), Value(SensorType.Load, "D3D 3D") }.Where(v => v is not null).Select(v => v!.Value).ToList();
        double? usage = loads.Count > 0 ? Math.Round(Math.Clamp(loads.Max(), 0, 100), 1) : null;

        // Temperatura: 0 °C i wartości poza zakresem oznaczają brak odczytu.
        var temp = Value(SensorType.Temperature, "GPU Core", "GPU Hot Spot", "GPU Temperature");
        double? temperature = temp is > 0 and < 150 ? Math.Round(temp.Value, 1) : null;

        // Taktowanie rdzenia: 0 oznacza brak odczytu lub uśpiony układ – pokazujemy jednak odczyt >= 0, o ile czujnik jest.
        var core = Value(SensorType.Clock, "GPU Core");
        var mem = Value(SensorType.Clock, "GPU Memory");

        // VRAM: pamięć dedykowana (nie „Shared” – to pamięć systemowa); wartości SmallData są w MB.
        var used = Value(SensorType.SmallData, "GPU Memory Used", "D3D Dedicated Memory Used");
        var total = Value(SensorType.SmallData, "GPU Memory Total", "D3D Dedicated Memory Total");
        if (total is null or <= 0)
        {
            var free = Value(SensorType.SmallData, "GPU Memory Free", "D3D Dedicated Memory Free");
            if (used is not null && free is not null) total = used + free;
        }
        long? vramUsed = used is >= 0 && total is > 0 ? (long)(used.Value * MegabyteToBytes) : null;
        long? vramTotal = total is > 0 && used is not null ? (long)(total.Value * MegabyteToBytes) : null;
        if (vramUsed is { } u && vramTotal is { } t && u > t) vramUsed = t;

        var power = Value(SensorType.Power, "GPU Package", "GPU Power", "GPU Core", "GPU Total");
        var fan = Value(SensorType.Fan, "GPU Fan");

        return new GpuStats(
            name,
            usage,
            temperature,
            core is >= 0 ? Math.Round(core.Value, 0) : null,
            mem is >= 0 ? Math.Round(mem.Value, 0) : null,
            vramUsed,
            vramTotal,
            power is > 0 ? Math.Round(power.Value, 1) : null, // 0 W = brak odczytu
            fan is >= 0 ? Math.Round(fan.Value, 0) : null);
    }
}
