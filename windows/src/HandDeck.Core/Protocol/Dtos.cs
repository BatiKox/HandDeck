using System.Text.Json;
using System.Text.Json.Serialization;

namespace HandDeck.Core.Protocol;

/// <summary>Stałe protokołu HandDeck (patrz /protocol/PROTOCOL.md).</summary>
public static class ProtocolConstants
{
    public const int Version = 1;
    public const int DefaultPort = 47800;
    public const int DiscoveryPort = 47801;
    public const string DiscoveryRequest = "HANDDECK_DISCOVER_V1";
    public const string PairContext = "handdeck-pair-v1";
    public const string HeaderNonce = "X-HD-Nonce";
    public const string HeaderTimestamp = "X-HD-Timestamp";
}

public static class Permissions
{
    public const string Volume = "volume";
    public const string Media = "media";
    public const string Monitor = "monitor";
    /// <summary>Przełączanie domyślnych urządzeń audio (wyjście/wejście) – bardziej inwazyjne niż zmiana głośności.</summary>
    public const string AudioDevices = "audiodevices";
    /// <summary>Uruchamianie makr zdefiniowanych na komputerze (wrażliwe – domyślnie WYŁĄCZONE dla nowo sparowanych urządzeń).</summary>
    public const string Macros = "macros";
    public static readonly string[] All = [Volume, Media, Monitor, AudioDevices, Macros];
    /// <summary>Uprawnienia nadawane nowo sparowanym urządzeniom (bez makr – włączane ręcznie).</summary>
    public static readonly string[] Default = [Volume, Media, Monitor, AudioDevices];
}

public static class Json
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
        WriteIndented = false,
    };
}

public sealed record ServerInfo(string App, int Protocol, string ServerId, string Name, bool PairingActive);

public sealed record PairRequest(string DeviceId, string DeviceName, string ClientNonce, string Proof);

public sealed record PairResponse(string Token, string ServerId, string ServerName, string[] Permissions, string Fingerprint);

public sealed record DiscoveryReply(string App, int Protocol, string ServerId, string Name, int Port, string Fingerprint, string[] Addresses);

public sealed record VolumeState(int Level, bool Muted, bool Available, string? DeviceName);

public sealed record MediaState(
    bool HasSession,
    string? Source,
    string? Title,
    string? Artist,
    string? Album,
    string PlaybackStatus,
    long PositionMs,
    long DurationMs,
    long UpdatedAtMs,
    bool CanPlayPause,
    bool CanNext,
    bool CanPrevious,
    bool CanSeek,
    string? ThumbnailId)
{
    public static MediaState None { get; } = new(false, null, null, null, null, "stopped", 0, 0, 0, false, false, false, false, null);
}

public sealed record CpuStats(string? Name, double? UsagePercent, double? TemperatureC, double? ClockMhz, double? PowerW, double[] CoreUsage);

public sealed record RamStats(long? TotalBytes, long? UsedBytes, long? AvailableBytes, double? UsagePercent);

/// <summary>Karta graficzna. Brak czujnika = null (Niedostępne). Pamięć VRAM w bajtach.</summary>
public sealed record GpuStats(
    string Name,
    double? UsagePercent,
    double? TemperatureC,
    double? ClockMhz,
    double? MemoryClockMhz,
    long? VramUsedBytes,
    long? VramTotalBytes,
    double? PowerW,
    double? FanRpm);

/// <summary>
/// Wolumin dyskowy (litera dysku). Pojemność i wolne miejsce w bajtach, prędkości w bajtach/s.
/// Temperatura pochodzi z S.M.A.R.T. fizycznego dysku i zwykle wymaga rozszerzonych czujników (uprawnienia administratora).
/// </summary>
public sealed record DiskStats(string Name, string? Label, string? Model, long? TotalBytes, long? FreeBytes, double? ReadBytesPerSec, double? WriteBytesPerSec, double? TemperatureC);

/// <summary>Karta sieciowa: prędkości w bajtach/s oraz łączna ilość przesłanych danych (od uruchomienia interfejsu). Kind: wifi | ethernet | usb | other.</summary>
public sealed record NetworkStats(string Name, string Kind, double? DownBytesPerSec, double? UpBytesPerSec, long? TotalReceivedBytes, long? TotalSentBytes);

/// <summary>Bateria komputera. <c>HasBattery</c> = false dla komputerów stacjonarnych (pozostałe pola null).</summary>
public sealed record BatteryStats(bool HasBattery, int? Percent, bool? IsCharging, bool? IsPluggedIn, int? RemainingMinutes);

public sealed record StatsSnapshot(
    long Timestamp, CpuStats Cpu, RamStats Ram, long UptimeSeconds,
    GpuStats[]? Gpus = null, DiskStats[]? Disks = null, NetworkStats[]? Network = null, BatteryStats? Battery = null);

/// <summary>
/// Aplikacja w mikserze głośności (sesje audio tego samego programu są grupowane).
/// <c>Id</c> = krótki, stabilny skrót identyfikatora grupy; <c>IconId</c> = skrót zawartości ikony (null = brak ikony).
/// </summary>
public sealed record MixerSession(string Id, string Name, int ProcessId, int Volume, bool Muted, bool Active, bool IsSystem, string? IconId);

public sealed record MixerState(MixerSession[] Sessions)
{
    public static MixerState Empty { get; } = new([]);
}

/// <summary>Urządzenie audio; <c>Id</c> = 16-znakowy skrót identyfikatora punktu końcowego, <c>Flow</c> = output | input.</summary>
public sealed record AudioDevice(string Id, string Name, bool IsDefault);

public sealed record AudioDevicesState(AudioDevice[] Output, AudioDevice[] Input)
{
    public static AudioDevicesState Empty { get; } = new([], []);
}

public sealed record AudioDeviceSetRequest(string Flow, string DeviceId);

public sealed record MixerSetRequest(string SessionId, int? Level, bool? Muted);

/// <summary>Okno na pierwszym planie. <c>ProcessId</c> pozwala dopasować sesję miksera (wyciszenie aplikacji).</summary>
public sealed record FocusState(bool Available, string? Title, string? ProcessName, int ProcessId)
{
    public static FocusState None { get; } = new(false, null, null, 0);
}

public sealed record VolumeRequest(int? Level, bool? Muted);

public sealed record MediaCommandRequest(string Command, long? PositionMs);

public sealed record StateResponse(VolumeState Volume, MediaState Media, StatsSnapshot? Stats);

public sealed record PingResponse(long T);

/// <summary>Polecenia mediów obsługiwane przez serwer.</summary>
public static class MediaCommands
{
    public const string Play = "play";
    public const string Pause = "pause";
    public const string Toggle = "toggle";
    public const string Next = "next";
    public const string Previous = "previous";
    public const string Seek = "seek";
    public static readonly string[] All = [Play, Pause, Toggle, Next, Previous, Seek];
}
