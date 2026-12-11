using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using HandDeck.Core.Logging;
using HandDeck.Core.Protocol;
using HandDeck.Core.Services;
using NAudio.CoreAudioApi;

namespace HandDeck.Platform;

/// <summary>
/// Lista aktywnych urządzeń audio i przełączanie urządzenia domyślnego (wyjście / wejście).
/// Windows nie udostępnia oficjalnego API do zmiany urządzenia domyślnego – używamy nieudokumentowanego interfejsu COM
/// IPolicyConfig (jak SoundSwitch). Nie wymaga uprawnień administratora; może przestać działać po aktualizacji systemu –
/// wtedy <see cref="SetDefault"/> zwraca false, a błąd trafia do dziennika.
/// Domyślne urządzenie ustawiamy dla wszystkich ról (Console, Multimedia, Communications).
/// </summary>
public sealed class AudioDeviceService : IAudioDeviceService
{
    private readonly MMDeviceEnumerator _enumerator = new();
    private readonly ActivityLog? _log;
    private readonly MMDeviceNotificationClient? _notifications;
    private int _pending;
    private bool _disposed;

    public event Action? Changed;

    public AudioDeviceService(ActivityLog? log = null)
    {
        _log = log;
        try
        {
            _notifications = _enumerator.CreateNotificationClient(false);
            // zdarzenia systemowe przychodzą seriami (jedna zmiana = kilka zdarzeń) – scalamy je krótkim opóźnieniem
            _notifications.DefaultDeviceChanged += (_, _) => Notify();
            _notifications.DeviceAdded += (_, _) => Notify();
            _notifications.DeviceRemoved += (_, _) => Notify();
            _notifications.DeviceStateChanged += (_, _) => Notify();
        }
        catch (Exception ex)
        {
            _log?.Add(LogCategory.Error, $"Urządzenia audio: brak powiadomień o zmianach: {ex.Message}");
        }
    }

    private void Notify()
    {
        if (_disposed || Interlocked.Exchange(ref _pending, 1) == 1) return;
        _ = Task.Run(async () =>
        {
            await Task.Delay(250);
            Interlocked.Exchange(ref _pending, 0);
            if (!_disposed) Changed?.Invoke();
        });
    }

    private static string Id(string endpointId) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(endpointId)))[..16].ToLowerInvariant();

    public AudioDevicesState Get()
    {
        try
        {
            return new AudioDevicesState(List(DataFlow.Render), List(DataFlow.Capture));
        }
        catch (Exception ex)
        {
            _log?.Add(LogCategory.Error, $"Urządzenia audio: nie można odczytać listy: {ex.Message}");
            return AudioDevicesState.Empty;
        }
    }

    private AudioDevice[] List(DataFlow flow)
    {
        string? defaultId = null;
        try
        {
            if (_enumerator.HasDefaultAudioEndpoint(flow, Role.Multimedia))
            {
                using var d = _enumerator.GetDefaultAudioEndpoint(flow, Role.Multimedia);
                defaultId = d.ID;
            }
        }
        catch (COMException) { }

        var result = new List<AudioDevice>();
        foreach (var d in _enumerator.EnumerateAudioEndPoints(flow, DeviceState.Active))
        {
            using (d) result.Add(new AudioDevice(Id(d.ID), d.FriendlyName, d.ID == defaultId));
        }
        return [.. result.OrderByDescending(x => x.IsDefault).ThenBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase)];
    }

    public bool SetDefault(string flow, string deviceId)
    {
        var dataFlow = flow switch { "output" => DataFlow.Render, "input" => DataFlow.Capture, _ => (DataFlow?)null };
        if (dataFlow is null) return false;
        try
        {
            string? endpointId = null;
            foreach (var d in _enumerator.EnumerateAudioEndPoints(dataFlow.Value, DeviceState.Active))
            {
                using (d) { if (Id(d.ID) == deviceId) endpointId = d.ID; }
            }
            if (endpointId is null) return false; // tylko istniejące, aktywne urządzenia (walidacja wejścia)

            var policy = (IPolicyConfig)new PolicyConfigClient();
            try
            {
                foreach (var role in new[] { Role.Console, Role.Multimedia, Role.Communications })
                {
                    var hr = policy.SetDefaultEndpoint(endpointId, (int)role);
                    if (hr != 0) throw new COMException("SetDefaultEndpoint", hr);
                }
            }
            finally
            {
                Marshal.ReleaseComObject(policy);
            }
            return true;
        }
        catch (Exception ex)
        {
            _log?.Add(LogCategory.Error, $"Urządzenia audio: zmiana urządzenia domyślnego nie powiodła się: {ex.Message}");
            return false;
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        try { _notifications?.Dispose(); } catch { }
        _enumerator.Dispose();
    }

    // ---- nieudokumentowany interfejs COM (Windows 10/11); kolejność metod = układ tablicy wirtualnej ----

    [ComImport, Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9")]
    private class PolicyConfigClient { }

    [ComImport, Guid("F8679F50-850A-41CF-9C72-430F290290C8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPolicyConfig
    {
        [PreserveSig] int GetMixFormat(IntPtr deviceName, IntPtr format);
        [PreserveSig] int GetDeviceFormat(IntPtr deviceName, int isDefault, IntPtr format);
        [PreserveSig] int ResetDeviceFormat(IntPtr deviceName);
        [PreserveSig] int SetDeviceFormat(IntPtr deviceName, IntPtr endpointFormat, IntPtr mixFormat);
        [PreserveSig] int GetProcessingPeriod(IntPtr deviceName, int isDefault, IntPtr defaultPeriod, IntPtr minimumPeriod);
        [PreserveSig] int SetProcessingPeriod(IntPtr deviceName, IntPtr period);
        [PreserveSig] int GetShareMode(IntPtr deviceName, IntPtr mode);
        [PreserveSig] int SetShareMode(IntPtr deviceName, IntPtr mode);
        [PreserveSig] int GetPropertyValue(IntPtr deviceName, int fxStore, IntPtr key, IntPtr value);
        [PreserveSig] int SetPropertyValue(IntPtr deviceName, int fxStore, IntPtr key, IntPtr value);
        [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string deviceName, int role);
        [PreserveSig] int SetEndpointVisibility(IntPtr deviceName, int visible);
    }
}
