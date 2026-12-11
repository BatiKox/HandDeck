using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using HandDeck.Core.Logging;
using HandDeck.Core.Protocol;
using HandDeck.Core.Services;
using LibreHardwareMonitor.Hardware;

namespace HandDeck.Platform;

/// <summary>
/// CPU przez LibreHardwareMonitor, RAM przez GlobalMemoryStatusEx. Odpytywanie działa tylko między Start() a Stop().
/// Czujniki niedostępne bez uprawnień administratora (np. temperatura CPU) zwracają null – nigdy wartości zmyślone.
/// </summary>
public sealed partial class HardwareSensorService : ISensorService
{
    private readonly ActivityLog? _log;
    private readonly object _lock = new();
    private readonly SystemStatsReader _system = new();
    private Computer? _computer;
    private Timer? _timer;
    private bool _openFailed;
    private int _busy;

    public StatsSnapshot? Latest { get; private set; }
    public event Action<StatsSnapshot>? Updated;

    public HardwareSensorService(ActivityLog? log = null) => _log = log;

    public void Start(int intervalMs)
    {
        lock (_lock)
        {
            _timer?.Dispose();
            EnsureOpen();
            var interval = Math.Clamp(intervalMs, 250, 60_000);
            // Pierwszy odczyt obciążenia CPU po otwarciu jest niemiarodajny – pomijamy go (wstępne Update).
            try { _computer?.Hardware.FirstOrDefault(h => h.HardwareType == HardwareType.Cpu)?.Update(); } catch { }
            _system.Reset(); // baza do liczenia prędkości dysków i sieci
            _timer = new Timer(_ => Tick(), null, Math.Min(interval, 500), interval);
        }
    }

    public void Stop()
    {
        lock (_lock)
        {
            _timer?.Dispose();
            _timer = null;
            Latest = null;
            try { _computer?.Close(); } catch { }
            _computer = null; // zwalnia zasoby/sterownik, gdy nikt nie słucha
        }
    }

    private void EnsureOpen()
    {
        if (_computer is not null || _openFailed) return;
        try
        {
            var c = new Computer { IsCpuEnabled = true, IsGpuEnabled = true, IsStorageEnabled = true };
            c.Open();
            _computer = c;
        }
        catch (Exception ex)
        {
            _openFailed = true;
            _log?.Add(LogCategory.Error, $"Czujniki CPU niedostępne (LibreHardwareMonitor): {ex.Message}");
        }
    }

    private void Tick()
    {
        if (Interlocked.Exchange(ref _busy, 1) == 1) return;
        try
        {
            StatsSnapshot snap;
            lock (_lock)
            {
                if (_timer is null) return;
                var (disks, network, battery) = _system.Read(ReadStorageTemperatures());
                snap = new StatsSnapshot(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), ReadCpu(), ReadRam(), Environment.TickCount64 / 1000, ReadGpus(), disks, network, battery);
            }
            Latest = snap;
            Updated?.Invoke(snap);
        }
        catch (Exception ex)
        {
            _log?.Add(LogCategory.Error, $"Odczyt czujników nie powiódł się: {ex.Message}");
        }
        finally
        {
            Interlocked.Exchange(ref _busy, 0);
        }
    }

    private CpuStats ReadCpu()
    {
        var cpu = _computer?.Hardware.FirstOrDefault(h => h.HardwareType == HardwareType.Cpu);
        if (cpu is null) return new CpuStats(null, null, null, null, null, []);
        cpu.Update();
        return CpuSensorSelector.Select(cpu.Name, cpu.Sensors.Select(s => new SensorReading(s.SensorType, s.Name, s.Value)));
    }

    /// <summary>
    /// Temperatury dysków z S.M.A.R.T. (LibreHardwareMonitor). Zwykle wymagają uprawnień administratora (rozszerzone
    /// czujniki) – bez nich lista jest pusta i temperatura dysku to „Niedostępne”. Przypisanie do woluminów: po literach
    /// dysków (jeśli biblioteka je udostępnia), w przeciwnym razie po modelu dysku (tylko gdy jednoznaczne).
    /// </summary>
    private StorageTemperatures ReadStorageTemperatures()
    {
        var byLetter = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        var byName = new List<(string Name, double Temp)>();
        if (_computer is null) return new StorageTemperatures(byLetter, byName);
        foreach (var hw in _computer.Hardware.Where(h => h.HardwareType == HardwareType.Storage))
        {
            try
            {
                hw.Update();
                var temp = hw.Sensors.Where(s => s.SensorType == SensorType.Temperature && s.Value is > 0 and < 150).Select(s => (double?)s.Value).FirstOrDefault();
                if (temp is null) continue;
                var t = Math.Round(temp.Value, 1);
                byName.Add((hw.Name, t));
                // litery woluminów, jeśli biblioteka je udostępnia (właściwość DriveInfos jest wewnętrzna – odczyt przez refleksję)
                var prop = hw.GetType().GetProperty("DriveInfos", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                if (prop?.GetValue(hw) is DriveInfo[] drives)
                    foreach (var d in drives) byLetter[d.Name.TrimEnd('\\')] = t;
            }
            catch (Exception ex)
            {
                _log?.Add(LogCategory.Error, $"Odczyt temperatury dysku ({hw.Name}) nie powiódł się: {ex.Message}");
            }
        }
        return new StorageTemperatures(byLetter, byName);
    }

    private GpuStats[] ReadGpus()
    {
        if (_computer is null) return [];
        var result = new List<GpuStats>();
        foreach (var hw in _computer.Hardware.Where(h => h.HardwareType is HardwareType.GpuNvidia or HardwareType.GpuAmd or HardwareType.GpuIntel))
        {
            try
            {
                hw.Update();
                result.Add(GpuSensorSelector.Select(hw.Name, hw.Sensors.Select(s => new SensorReading(s.SensorType, s.Name, s.Value))));
            }
            catch (Exception ex)
            {
                _log?.Add(LogCategory.Error, $"Odczyt GPU ({hw.Name}) nie powiódł się: {ex.Message}");
            }
        }
        // karty dedykowane (z VRAM) przed zintegrowanymi
        return [.. result.OrderByDescending(g => g.VramTotalBytes ?? 0)];
    }

    private static RamStats ReadRam()
    {
        var m = new MemoryStatusEx { Length = (uint)Marshal.SizeOf<MemoryStatusEx>() };
        if (!GlobalMemoryStatusEx(ref m) || m.TotalPhys == 0) return new RamStats(null, null, null, null);
        var total = (long)m.TotalPhys;
        var avail = (long)m.AvailPhys;
        var used = total - avail;
        return new RamStats(total, used, avail, Math.Round(used * 100.0 / total, 1));
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatusEx
    {
        public uint Length;
        public uint MemoryLoad;
        public ulong TotalPhys;
        public ulong AvailPhys;
        public ulong TotalPageFile;
        public ulong AvailPageFile;
        public ulong TotalVirtual;
        public ulong AvailVirtual;
        public ulong AvailExtendedVirtual;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx lpBuffer);

    public void Dispose()
    {
        Stop();
        _system.Dispose();
    }
}
