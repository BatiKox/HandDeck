using System.Security.Cryptography;
using HandDeck.Core.Logging;
using HandDeck.Core.Protocol;
using HandDeck.Core.Services;
using Windows.Media.Control;
using Windows.Storage.Streams;

namespace HandDeck.Platform;

/// <summary>
/// Sesje multimedialne Windows (System Media Transport Controls): Spotify, przeglądarki (YouTube), VLC itd. –
/// wszystko, co rejestruje sesję w systemie. Nie wymaga logowania ani zewnętrznych API.
/// </summary>
public sealed class SmtcMediaService : IMediaService
{
    private readonly ActivityLog? _log;
    private readonly SemaphoreSlim _refreshLock = new(1, 1);
    private readonly Dictionary<string, byte[]> _thumbs = new();
    private readonly Queue<string> _thumbOrder = new();
    private readonly object _stateLock = new();
    private readonly CancellationTokenSource _cts = new();
    private GlobalSystemMediaTransportControlsSessionManager? _manager;
    private GlobalSystemMediaTransportControlsSession? _session;
    private MediaState _state = MediaState.None;
    private string? _lastTrackKey;
    private string? _lastThumbId;
    private int _pending;

    public event Action<MediaState>? Changed;

    public SmtcMediaService(ActivityLog? log = null)
    {
        _log = log;
        _ = Task.Run(InitAsync);
    }

    private async Task InitAsync()
    {
        try
        {
            _manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            _manager.CurrentSessionChanged += (_, _) => AttachSession();
            _manager.SessionsChanged += (_, _) => AttachSession();
            AttachSession();
        }
        catch (Exception ex)
        {
            _log?.Add(LogCategory.Error, $"Multimedia: menedżer sesji Windows niedostępny: {ex.Message}");
        }
    }

    private void AttachSession()
    {
        try
        {
            lock (_stateLock)
            {
                if (_session is not null)
                {
                    _session.MediaPropertiesChanged -= OnSessionEvent;
                    _session.PlaybackInfoChanged -= OnSessionEvent;
                    _session.TimelinePropertiesChanged -= OnSessionEvent;
                }
                _session = _manager?.GetCurrentSession();
                if (_session is not null)
                {
                    _session.MediaPropertiesChanged += OnSessionEvent;
                    _session.PlaybackInfoChanged += OnSessionEvent;
                    _session.TimelinePropertiesChanged += OnSessionEvent;
                }
            }
        }
        catch (Exception ex)
        {
            _log?.Add(LogCategory.Error, $"Multimedia: błąd podłączania sesji: {ex.Message}");
        }
        ScheduleRefresh();
    }

    private void OnSessionEvent(GlobalSystemMediaTransportControlsSession s, object _) => ScheduleRefresh();

    /// <summary>Zdarzenia SMTC przychodzą seriami – odświeżamy z krótkim opóźnieniem (debounce).</summary>
    private void ScheduleRefresh()
    {
        if (Interlocked.Exchange(ref _pending, 1) == 1) return;
        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(120, _cts.Token);
                Interlocked.Exchange(ref _pending, 0);
                await RefreshAsync();
            }
            catch (OperationCanceledException) { }
        });
    }

    private async Task RefreshAsync()
    {
        await _refreshLock.WaitAsync(_cts.Token);
        try
        {
            GlobalSystemMediaTransportControlsSession? s;
            lock (_stateLock) s = _session;
            MediaState state;
            if (s is null) state = MediaState.None;
            else
            {
                var props = await s.TryGetMediaPropertiesAsync();
                var playback = s.GetPlaybackInfo();
                var tl = s.GetTimelineProperties();
                var controls = playback.Controls;
                var status = playback.PlaybackStatus switch
                {
                    GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing => "playing",
                    GlobalSystemMediaTransportControlsSessionPlaybackStatus.Paused => "paused",
                    _ => "stopped",
                };

                var nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                var duration = Math.Max(0, (long)(tl.EndTime - tl.StartTime).TotalMilliseconds);
                var position = (long)(tl.Position - tl.StartTime).TotalMilliseconds;
                if (status == "playing" && tl.LastUpdatedTime.Year > 2000)
                {
                    var rate = playback.PlaybackRate ?? 1.0;
                    position += (long)((DateTimeOffset.UtcNow - tl.LastUpdatedTime).TotalMilliseconds * rate);
                }
                position = duration > 0 ? Math.Clamp(position, 0, duration) : Math.Max(0, position);

                var trackKey = $"{s.SourceAppUserModelId}|{props.Title}|{props.Artist}|{props.AlbumTitle}";
                string? thumbId = _lastThumbId;
                if (trackKey != _lastTrackKey || (thumbId is null && props.Thumbnail is not null))
                {
                    thumbId = await LoadThumbnailAsync(props);
                    _lastTrackKey = trackKey;
                    _lastThumbId = thumbId;
                }

                state = new MediaState(true, FriendlySource(s.SourceAppUserModelId), Clean(props.Title), Clean(props.Artist), Clean(props.AlbumTitle),
                    status, position, duration, nowMs,
                    controls.IsPlayEnabled || controls.IsPauseEnabled,
                    controls.IsNextEnabled, controls.IsPreviousEnabled, controls.IsPlaybackPositionEnabled && duration > 0, thumbId);
            }
            lock (_stateLock) _state = state;
            Changed?.Invoke(state);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _log?.Add(LogCategory.Error, $"Multimedia: odświeżenie sesji nie powiodło się: {ex.Message}");
        }
        finally
        {
            _refreshLock.Release();
        }
    }

    private async Task<string?> LoadThumbnailAsync(GlobalSystemMediaTransportControlsSessionMediaProperties props)
    {
        try
        {
            if (props.Thumbnail is null) return null;
            using var stream = await props.Thumbnail.OpenReadAsync();
            if (stream.Size is 0 or > 5_000_000) return null;
            var buffer = new byte[stream.Size];
            using var reader = new DataReader(stream.GetInputStreamAt(0));
            await reader.LoadAsync((uint)stream.Size);
            reader.ReadBytes(buffer);
            var id = Convert.ToHexString(SHA256.HashData(buffer))[..32].ToLowerInvariant();
            lock (_thumbs)
            {
                if (_thumbs.TryAdd(id, buffer))
                {
                    _thumbOrder.Enqueue(id);
                    while (_thumbOrder.Count > 4) _thumbs.Remove(_thumbOrder.Dequeue());
                }
            }
            return id;
        }
        catch (Exception)
        {
            return null; // okładka jest opcjonalna
        }
    }

    private static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private static string? FriendlySource(string? appId)
    {
        if (string.IsNullOrWhiteSpace(appId)) return null;
        var id = appId;
        var bang = id.IndexOf('!');
        if (bang >= 0 && bang < id.Length - 1) id = id[(bang + 1)..];
        else if (id.Contains('_')) id = id[..id.IndexOf('_')];
        if (id.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) id = id[..^4];
        return id;
    }

    public MediaState Get()
    {
        lock (_stateLock)
        {
            // Pozycja jest ekstrapolowana po stronie klienta na podstawie UpdatedAtMs.
            return _state;
        }
    }

    public byte[]? GetThumbnail(string thumbnailId)
    {
        lock (_thumbs) return _thumbs.GetValueOrDefault(thumbnailId);
    }

    public async Task<bool> CommandAsync(string command, long? positionMs)
    {
        GlobalSystemMediaTransportControlsSession? s;
        lock (_stateLock) s = _session;
        if (s is null) return false;
        try
        {
            var ok = command switch
            {
                MediaCommands.Play => await s.TryPlayAsync(),
                MediaCommands.Pause => await s.TryPauseAsync(),
                MediaCommands.Toggle => await s.TryTogglePlayPauseAsync(),
                MediaCommands.Next => await s.TrySkipNextAsync(),
                MediaCommands.Previous => await s.TrySkipPreviousAsync(),
                MediaCommands.Seek when positionMs is { } p =>
                    await s.TryChangePlaybackPositionAsync(s.GetTimelineProperties().StartTime.Ticks + TimeSpan.FromMilliseconds(p).Ticks),
                _ => false,
            };
            if (ok) ScheduleRefresh();
            return ok;
        }
        catch (Exception ex)
        {
            _log?.Add(LogCategory.Error, $"Multimedia: polecenie '{command}' nie powiodło się: {ex.Message}");
            return false;
        }
    }

    public void Dispose()
    {
        _cts.Cancel();
        lock (_stateLock)
        {
            if (_session is not null)
            {
                _session.MediaPropertiesChanged -= OnSessionEvent;
                _session.PlaybackInfoChanged -= OnSessionEvent;
                _session.TimelinePropertiesChanged -= OnSessionEvent;
                _session = null;
            }
        }
        _cts.Dispose();
    }
}
