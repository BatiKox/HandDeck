using System.Text.RegularExpressions;
using HandDeck.Core.Protocol;
using LibreHardwareMonitor.Hardware;

namespace HandDeck.Platform;

public readonly record struct SensorReading(SensorType Type, string Name, float? Value);

/// <summary>
/// Wybór czujników CPU niezależny od producenta. LibreHardwareMonitor nazywa je różnie:
/// Intel – „CPU Core #n”, „CPU Package”; AMD (Ryzen) – „Core #n”, „Core #n (SMU)”, „Package”, „Core (Tctl/Tdie)”.
/// Brak czujnika = null („Niedostępne”), nigdy wartość zmyślona.
/// </summary>
public static partial class CpuSensorSelector
{
    [GeneratedRegex(@"^(?:CPU )?Core #(\d+)(?!.*\(SMU\))", RegexOptions.IgnoreCase)]
    private static partial Regex CoreRegex();

    /// <summary>Taktowanie pojedynczego rdzenia: dokładnie "Core #n" / "CPU Core #n" (bez "(Effective)", "VID", "(SMU)").</summary>
    [GeneratedRegex(@"^(?:CPU )?Core #\d+$", RegexOptions.IgnoreCase)]
    private static partial Regex ClockRegex();

    private static bool Valid(float? v) => v is { } f && !float.IsNaN(f) && !float.IsInfinity(f);

    public static CpuStats Select(string? name, IEnumerable<SensorReading> sensors)
    {
        var all = sensors.ToList();

        double? First(SensorType type, params string[] names)
        {
            foreach (var n in names)
                foreach (var s in all)
                    if (s.Type == type && string.Equals(s.Name, n, StringComparison.OrdinalIgnoreCase) && Valid(s.Value))
                        return Math.Round(s.Value!.Value, 1);
            return null;
        }

        var cores = all
            .Where(s => s.Type == SensorType.Load && Valid(s.Value) && CoreRegex().IsMatch(s.Name))
            .OrderBy(s => int.Parse(CoreRegex().Match(s.Name).Groups[1].Value))
            .ThenBy(s => s.Name, StringComparer.Ordinal)
            .Select(s => Math.Round((double)s.Value!.Value, 1))
            .ToArray();

        // Taktowanie: średnia z rdzeni (wartości 0 oznaczają brak odczytu).
        var clocks = all
            .Where(s => s.Type == SensorType.Clock && Valid(s.Value) && s.Value > 0 && ClockRegex().IsMatch(s.Name))
            .Select(s => (double)s.Value!.Value)
            .ToList();
        // AMD: gdy brak taktowania rdzeni, użyj średniej efektywnej
        if (clocks.Count == 0)
        {
            var avg = all.Where(s => s.Type == SensorType.Clock && Valid(s.Value) && s.Value > 0 &&
                                     string.Equals(s.Name, "Cores (Average Effective)", StringComparison.OrdinalIgnoreCase))
                .Select(s => s.Value).FirstOrDefault();
            if (avg is { } a) clocks.Add(a);
        }

        // Temperatura: 0 °C i wartości poza zakresem oznaczają brak odczytu.
        double? Temp(params string[] names)
        {
            foreach (var n in names)
                foreach (var s in all)
                    if (s.Type == SensorType.Temperature && string.Equals(s.Name, n, StringComparison.OrdinalIgnoreCase) && s.Value is > 0 and < 150)
                        return Math.Round(s.Value!.Value, 1);
            return null;
        }

        var temp = Temp("CPU Package", "Core (Tctl/Tdie)", "Core (Tdie)", "Core (Tctl)", "Core Max", "CPU Core #1", "Core #1")
                   ?? all.Where(s => s.Type == SensorType.Temperature && s.Value is > 0 and < 150).Select(s => (double?)Math.Round(s.Value!.Value, 1)).FirstOrDefault();

        // Moc: pakiet procesora (Intel „CPU Package”, AMD „Package”); 0 W oznacza brak odczytu.
        var power = First(SensorType.Power, "CPU Package", "Package");
        if (power is 0) power = null;
        power ??= all.Where(s => s.Type == SensorType.Power && Valid(s.Value) && s.Value > 0 && s.Name.Contains("Package", StringComparison.OrdinalIgnoreCase))
            .Select(s => (double?)Math.Round(s.Value!.Value, 1)).FirstOrDefault();

        return new CpuStats(
            name,
            First(SensorType.Load, "CPU Total"),
            temp,
            clocks.Count > 0 ? Math.Round(clocks.Average(), 0) : null,
            power,
            cores);
    }
}
