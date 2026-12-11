using HandDeck.Core.Protocol;

namespace HandDeck.Core.Services;

/// <summary>Głośność główna systemu (Windows Core Audio w warstwie Platform).</summary>
public interface IVolumeService : IDisposable
{
    VolumeState Get();
    /// <summary>Ustawia poziom (0-100) i/lub wyciszenie. Zwraca false, gdy urządzenie niedostępne.</summary>
    bool Set(int? level, bool? muted);
    event Action<VolumeState>? Changed;
}

/// <summary>Mikser głośności poszczególnych aplikacji (sesje audio domyślnego urządzenia wyjściowego).</summary>
public interface IMixerService : IDisposable
{
    MixerState Get();
    /// <summary>Ustawia głośność i/lub wyciszenie aplikacji; false, gdy aplikacja już nie istnieje.</summary>
    bool Set(string sessionId, int? level, bool? muted);
    byte[]? GetIcon(string iconId);
    /// <summary>Odpytywanie sesji działa tylko między Start() a Stop() (gdy ktoś subskrybuje mikser).</summary>
    void Start();
    void Stop();
    event Action<MixerState>? Changed;
}

/// <summary>Lista i przełączanie domyślnych urządzeń audio (wyjście i wejście).</summary>
public interface IAudioDeviceService : IDisposable
{
    AudioDevicesState Get();
    /// <summary>Ustawia domyślne urządzenie (flow: output | input). False, gdy urządzenie nie istnieje lub nie jest aktywne.</summary>
    bool SetDefault(string flow, string deviceId);
    /// <summary>Zmiana listy urządzeń lub urządzenia domyślnego (zdarzenia systemowe, bez odpytywania).</summary>
    event Action? Changed;
}

/// <summary>Sesje multimedialne systemu (Windows Media Session / SMTC).</summary>
public interface IMediaService : IDisposable
{
    MediaState Get();
    Task<bool> CommandAsync(string command, long? positionMs);
    byte[]? GetThumbnail(string thumbnailId);
    event Action<MediaState>? Changed;
}

/// <summary>Czujniki. Start/Stop pozwalają całkowicie wstrzymać odpytywanie, gdy nikt nie słucha.</summary>
public interface ISensorService : IDisposable
{
    void Start(int intervalMs);
    void Stop();
    StatsSnapshot? Latest { get; }
    event Action<StatsSnapshot>? Updated;
}

/// <summary>Okno na pierwszym planie (tytuł + proces). Odpytywanie tylko między Start() a Stop().</summary>
public interface IFocusService : IDisposable
{
    FocusState Get();
    void Start();
    void Stop();
    event Action<FocusState>? Changed;
}
