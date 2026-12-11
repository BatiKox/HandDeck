using HandDeck.Core.Logging;
using HandDeck.Core.Protocol;
using HandDeck.Core.Services;
using NAudio.CoreAudioApi;

namespace HandDeck.Platform;

/// <summary>Głośność główna i wyciszenie domyślnego urządzenia wyjściowego (Windows Core Audio przez NAudio).</summary>
public sealed class CoreAudioVolumeService : IVolumeService
{
    private readonly MMDeviceEnumerator _enumerator = new();
    private readonly ActivityLog? _log;
    private readonly object _lock = new();
    private MMDevice? _device;
    private MMDeviceNotificationClient? _notifications;
    private bool _disposed;

    public event Action<VolumeState>? Changed;

    public CoreAudioVolumeService(ActivityLog? log = null)
    {
        _log = log;
        Bind();
        try
        {
            _notifications = _enumerator.CreateNotificationClient(false);
            // Zdarzenia przychodzą na wątku audio systemu – nie wolno blokować, więc przenosimy pracę na pulę wątków.
            _notifications.DefaultDeviceChanged += (_, _) => Task.Run(OnDefaultDeviceChanged);
        }
        catch (Exception ex) { _log?.Add(LogCategory.Error, $"Audio: brak powiadomień o zmianie urządzenia: {ex.Message}"); }
    }

    private void Bind()
    {
        lock (_lock)
        {
            if (_disposed) return;
            Unbind();
            try
            {
                if (!_enumerator.HasDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia)) return;
                _device = _enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
                _device.AudioEndpointVolume.OnVolumeNotification += OnVolume;
            }
            catch (Exception ex)
            {
                _device = null;
                _log?.Add(LogCategory.Error, $"Audio: nie można otworzyć urządzenia wyjściowego: {ex.Message}");
            }
        }
    }

    private void Unbind()
    {
        if (_device is null) return;
        try { _device.AudioEndpointVolume.OnVolumeNotification -= OnVolume; } catch { }
        try { _device.Dispose(); } catch { }
        _device = null;
    }

    private void OnVolume(AudioVolumeNotificationData data) => Changed?.Invoke(Get());

    public VolumeState Get()
    {
        lock (_lock)
        {
            if (_device is null) return new VolumeState(0, false, false, null);
            try
            {
                var v = _device.AudioEndpointVolume;
                return new VolumeState((int)Math.Round(v.MasterVolumeLevelScalar * 100), v.Mute, true, _device.FriendlyName);
            }
            catch (Exception ex)
            {
                _log?.Add(LogCategory.Error, $"Audio: odczyt głośności nie powiódł się: {ex.Message}");
                return new VolumeState(0, false, false, null);
            }
        }
    }

    public bool Set(int? level, bool? muted)
    {
        lock (_lock)
        {
            if (_device is null) return false;
            try
            {
                var v = _device.AudioEndpointVolume;
                if (level is { } l) v.MasterVolumeLevelScalar = Math.Clamp(l, 0, 100) / 100f;
                if (muted is { } m) v.Mute = m;
                return true;
            }
            catch (Exception ex)
            {
                _log?.Add(LogCategory.Error, $"Audio: zmiana głośności nie powiodła się: {ex.Message}");
                return false;
            }
        }
    }

    private void OnDefaultDeviceChanged()
    {
        Bind();
        Changed?.Invoke(Get());
    }

    public void Dispose()
    {
        lock (_lock)
        {
            if (_disposed) return;
            _disposed = true;
            try { _notifications?.Dispose(); } catch { }
            Unbind();
        }
        _enumerator.Dispose();
    }
}
