using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using HandDeck.Core.Network;
using HandDeck.Core.Protocol;
using Microsoft.Win32.SafeHandles;

namespace HandDeck.Platform;

/// <summary>Temperatury dysków: po literach woluminów oraz po nazwach modeli (dopasowanie tylko jednoznaczne).</summary>
public sealed record StorageTemperatures(IReadOnlyDictionary<string, double> ByLetter, IReadOnlyList<(string Name, double Temp)> ByName)
{
    public double? For(string letter, string? model)
    {
        if (ByLetter.TryGetValue(letter, out var t)) return t;
        if (string.IsNullOrWhiteSpace(model)) return null;
        var matches = ByName.Where(n => n.Name.Contains(model, StringComparison.OrdinalIgnoreCase) || model.Contains(n.Name, StringComparison.OrdinalIgnoreCase)).ToList();
        return matches.Count == 1 ? matches[0].Temp : null; // niejednoznaczne (np. dwa takie same dyski) = niedostępne
    }
}
/// <summary>Czysta logika (testowalna) – bateria, prędkości i nazwy.</summary>
public static class StatsMath
{
    /// <summary>
    /// Interpretacja struktury SYSTEM_POWER_STATUS. flag: 128 = brak baterii, 255 = nieznany, 8 = ładowanie;
    /// ac: 1 = zasilanie sieciowe, 0 = bateria, 255 = nieznane; percent 255 = nieznany; lifeSeconds -1 = nieznany.
    /// </summary>
    public static BatteryStats Battery(byte ac, byte flag, byte percent, int lifeSeconds)
    {
        if ((flag & 128) != 0 || flag == 255 && percent == 255)
            return new BatteryStats(false, null, null, ac == 255 ? null : ac == 1, null);
        var plugged = ac == 255 ? (bool?)null : ac == 1;
        var charging = (flag & 8) != 0;
        int? pct = percent is >= 0 and <= 100 ? percent : null;
        // pozostały czas ma sens tylko podczas pracy na baterii
        int? minutes = !charging && plugged != true && lifeSeconds >= 0 ? lifeSeconds / 60 : null;
        return new BatteryStats(true, pct, charging, plugged, minutes);
    }

    /// <summary>Prędkość w bajtach/s z dwóch odczytów licznika; null, gdy licznik się zresetował lub brak odstępu czasu.</summary>
    public static double? Rate(long previous, long current, double elapsedSeconds)
    {
        if (elapsedSeconds <= 0.05 || current < previous) return null;
        return (current - previous) / elapsedSeconds;
    }

    /// <summary>
    /// Pseudo-interfejsy sterowników filtrujących (WFP, QoS, Npcap itp.) powielają ruch prawdziwej karty – pomijamy je.
    /// </summary>
    public static bool IsPseudoInterface(string name, string description)
    {
        var text = name + " " + description;
        string[] markers = ["LightWeight Filter", "Packet Driver", "QoS Packet Scheduler", "Native MAC Layer", "Virtual WiFi Filter", "WAN Miniport", "Teredo", "isatap", "Kernel Debugger"];
        return markers.Any(m => text.Contains(m, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Etykieta modelu z deskryptora urządzenia (vendor + produkt), np. „ADATA LEGEND 840”.</summary>
    public static string? Model(string? vendor, string? product)
    {
        var v = vendor?.Trim();
        var p = product?.Trim();
        if (string.IsNullOrEmpty(p)) return string.IsNullOrEmpty(v) ? null : v;
        // wiele dysków zgłasza vendor „NVMe”/„ATA” – nie wnosi informacji
        if (string.IsNullOrEmpty(v) || v.Equals("NVMe", StringComparison.OrdinalIgnoreCase) || v.Equals("ATA", StringComparison.OrdinalIgnoreCase)) return p;
        return p.StartsWith(v, StringComparison.OrdinalIgnoreCase) ? p : $"{v} {p}";
    }
}

/// <summary>
/// Dyski (pojemność, wolne miejsce, prędkości odczytu/zapisu), sieć (prędkości, ilość danych) i bateria – bez uprawnień
/// administratora. Prędkości wymagają dwóch odczytów, więc pierwszy odczyt po <see cref="Reset"/> zwraca null.
/// </summary>
public sealed class SystemStatsReader : IDisposable
{
    private readonly object _lock = new();
    private readonly Dictionary<string, string?> _models = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, (long recv, long sent, long ticks)> _net = new();
    private PdhDiskRates? _pdh;

    /// <summary>Zeruje bazę do liczenia prędkości (wywoływane przy starcie odpytywania).</summary>
    public void Reset()
    {
        lock (_lock)
        {
            _net.Clear();
            _pdh?.Dispose();
            _pdh = null;
        }
        Read(null); // odczyt bazowy
    }

    public (DiskStats[] disks, NetworkStats[] network, BatteryStats battery) Read(StorageTemperatures? diskTemps)
    {
        lock (_lock)
        {
            return (ReadDisks(diskTemps), ReadNetwork(), ReadBattery());
        }
    }

    // ------------------------------------------------------------------ dyski

    private DiskStats[] ReadDisks(StorageTemperatures? temps)
    {
        var drives = new List<DriveInfo>();
        try
        {
            drives.AddRange(DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed && d.IsReady));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return []; }

        var letters = drives.Select(d => d.Name.TrimEnd('\\')).OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
        if (_pdh is null || !_pdh.Letters.SequenceEqual(letters)) { _pdh?.Dispose(); _pdh = PdhDiskRates.TryCreate(letters); }
        _pdh?.Collect();

        var result = new List<DiskStats>();
        foreach (var d in drives.OrderBy(d => d.Name, StringComparer.OrdinalIgnoreCase))
        {
            var letter = d.Name.TrimEnd('\\');
            long? total = null, free = null;
            string? label = null;
            try { total = d.TotalSize; free = d.AvailableFreeSpace; label = string.IsNullOrWhiteSpace(d.VolumeLabel) ? null : d.VolumeLabel; }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }

            if (!_models.TryGetValue(letter, out var model)) _models[letter] = model = DiskIo.QueryModel(letter);
            double? read = null, write = null;
            _pdh?.TryGet(letter, out read, out write);
            var temp = temps?.For(letter, model);
            result.Add(new DiskStats(letter, label, model, total, free, read, write, temp));
        }
        return [.. result];
    }

    // ------------------------------------------------------------------ sieć

    private NetworkStats[] ReadNetwork()
    {
        var now = Environment.TickCount64;
        var seen = new HashSet<string>();
        var result = new List<NetworkStats>();
        NetworkInterface[] nics;
        try { nics = NetworkInterface.GetAllNetworkInterfaces(); }
        catch (NetworkInformationException) { return []; }

        foreach (var nic in nics)
        {
            if (nic.OperationalStatus != OperationalStatus.Up || nic.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel) continue;
            if (StatsMath.IsPseudoInterface(nic.Name, nic.Description)) continue;
            long recv, sent;
            try { var st = nic.GetIPv4Statistics(); recv = st.BytesReceived; sent = st.BytesSent; }
            catch (Exception ex) when (ex is NetworkInformationException or PlatformNotSupportedException) { continue; }

            var ip = nic.GetIPProperties().UnicastAddresses.FirstOrDefault(a => a.Address.AddressFamily == AddressFamily.InterNetwork)?.Address;
            var kind = ip is null ? ConnectionKind.Other : NetworkInfo.Classify(nic, ip);
            seen.Add(nic.Id);

            double? down = null, up = null;
            if (_net.TryGetValue(nic.Id, out var prev))
            {
                var elapsed = (now - prev.ticks) / 1000.0;
                down = StatsMath.Rate(prev.recv, recv, elapsed);
                up = StatsMath.Rate(prev.sent, sent, elapsed);
            }
            _net[nic.Id] = (recv, sent, now);
            result.Add(new NetworkStats(nic.Name, KindName(kind), down is { } d ? Math.Round(d) : null, up is { } u ? Math.Round(u) : null, recv, sent));
        }
        foreach (var gone in _net.Keys.Where(k => !seen.Contains(k)).ToList()) _net.Remove(gone);
        // najpierw interfejsy z największym ruchem; wirtualne bez ruchu na końcu
        return [.. result.OrderByDescending(n => (n.TotalReceivedBytes ?? 0) + (n.TotalSentBytes ?? 0)).Take(8)];
    }

    private static string KindName(ConnectionKind k) => k switch
    {
        ConnectionKind.Wifi => "wifi",
        ConnectionKind.Ethernet => "ethernet",
        ConnectionKind.UsbTether => "usb",
        _ => "other",
    };

    // ------------------------------------------------------------------ bateria

    private static BatteryStats ReadBattery()
    {
        if (!GetSystemPowerStatus(out var s)) return new BatteryStats(false, null, null, null, null);
        return StatsMath.Battery(s.ACLineStatus, s.BatteryFlag, s.BatteryLifePercent, s.BatteryLifeTime);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SystemPowerStatus
    {
        public byte ACLineStatus;
        public byte BatteryFlag;
        public byte BatteryLifePercent;
        public byte SystemStatusFlag;
        public int BatteryLifeTime;
        public int BatteryFullLifeTime;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetSystemPowerStatus(out SystemPowerStatus status);

    public void Dispose()
    {
        lock (_lock) { _pdh?.Dispose(); _pdh = null; }
    }
}

/// <summary>Prędkości odczytu/zapisu woluminów z liczników wydajności (PDH, nazwy angielskie – niezależne od języka systemu).</summary>
internal sealed class PdhDiskRates : IDisposable
{
    private IntPtr _query;
    private readonly Dictionary<string, (IntPtr read, IntPtr write)> _counters = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyList<string> Letters { get; }

    private PdhDiskRates(IReadOnlyList<string> letters) => Letters = letters;

    public static PdhDiskRates? TryCreate(IReadOnlyList<string> letters)
    {
        var p = new PdhDiskRates(letters);
        if (PdhOpenQuery(null, IntPtr.Zero, out p._query) != 0) return null;
        foreach (var l in letters)
        {
            if (PdhAddEnglishCounterW(p._query, $@"\LogicalDisk({l})\Disk Read Bytes/sec", IntPtr.Zero, out var r) == 0
                && PdhAddEnglishCounterW(p._query, $@"\LogicalDisk({l})\Disk Write Bytes/sec", IntPtr.Zero, out var w) == 0)
                p._counters[l] = (r, w);
        }
        PdhCollectQueryData(p._query); // baza dla pierwszego odczytu prędkości
        return p;
    }

    public void Collect()
    {
        if (_query != IntPtr.Zero) PdhCollectQueryData(_query);
    }

    public bool TryGet(string letter, out double? read, out double? write)
    {
        read = write = null;
        if (!_counters.TryGetValue(letter, out var c)) return false;
        read = Value(c.read);
        write = Value(c.write);
        return read is not null || write is not null;
    }

    private static double? Value(IntPtr counter)
    {
        if (PdhGetFormattedCounterValue(counter, 0x200 /* PDH_FMT_DOUBLE */, out _, out var v) != 0 || v.CStatus != 0) return null;
        return double.IsNaN(v.Value) || v.Value < 0 ? null : Math.Round(v.Value);
    }

    public void Dispose()
    {
        if (_query != IntPtr.Zero) { PdhCloseQuery(_query); _query = IntPtr.Zero; }
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct FmtCounterValue
    {
        [FieldOffset(0)] public uint CStatus;
        [FieldOffset(8)] public double Value;
    }

    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    private static extern uint PdhOpenQuery(string? dataSource, IntPtr userData, out IntPtr query);

    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    private static extern uint PdhAddEnglishCounterW(IntPtr query, string fullCounterPath, IntPtr userData, out IntPtr counter);

    [DllImport("pdh.dll")]
    private static extern uint PdhCollectQueryData(IntPtr query);

    [DllImport("pdh.dll")]
    private static extern uint PdhGetFormattedCounterValue(IntPtr counter, uint format, out uint type, out FmtCounterValue value);

    [DllImport("pdh.dll")]
    private static extern uint PdhCloseQuery(IntPtr query);
}

/// <summary>Model fizycznego dysku woluminu (IOCTL_STORAGE_QUERY_PROPERTY na uchwycie woluminu – bez administratora).</summary>
internal static class DiskIo
{
    private const uint IoctlStorageQueryProperty = 0x2D1400;

    public static string? QueryModel(string letter)
    {
        try
        {
            using var h = CreateFile($@"\\.\{letter}", 0, 3 /* FILE_SHARE_READ|WRITE */, IntPtr.Zero, 3 /* OPEN_EXISTING */, 0, IntPtr.Zero);
            if (h.IsInvalid) return null;
            var query = new byte[12]; // STORAGE_PROPERTY_QUERY: PropertyId=0 (StorageDeviceProperty), QueryType=0 (StandardQuery)
            var buf = new byte[1024];
            if (!DeviceIoControl(h, IoctlStorageQueryProperty, query, query.Length, buf, buf.Length, out var returned, IntPtr.Zero) || returned < 40) return null;
            // STORAGE_DEVICE_DESCRIPTOR: VendorIdOffset @12, ProductIdOffset @16 (DWORD)
            var vendor = Ascii(buf, BitConverter.ToInt32(buf, 12));
            var product = Ascii(buf, BitConverter.ToInt32(buf, 16));
            return StatsMath.Model(vendor, product);
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or ArgumentException) { return null; }
    }

    private static string? Ascii(byte[] buf, int offset)
    {
        if (offset <= 0 || offset >= buf.Length) return null;
        var end = Array.IndexOf(buf, (byte)0, offset);
        if (end < 0) end = buf.Length;
        return Encoding.ASCII.GetString(buf, offset, end - offset);
    }

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern SafeFileHandle CreateFile(string fileName, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeviceIoControl(SafeFileHandle device, uint code, byte[] inBuffer, int inSize, byte[] outBuffer, int outSize, out int returned, IntPtr overlapped);
}
