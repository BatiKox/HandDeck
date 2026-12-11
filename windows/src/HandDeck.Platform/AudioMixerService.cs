using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Security.Cryptography;
using System.Text;
using HandDeck.Core.Logging;
using HandDeck.Core.Protocol;
using HandDeck.Core.Services;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;

namespace HandDeck.Platform;

/// <summary>
/// Mikser głośności aplikacji: sesje audio domyślnego urządzenia wyjściowego (Windows Core Audio), grupowane wg programu
/// (jak w systemowym mikserze). Sesje są odpytywane tylko, gdy ktoś subskrybuje mikser (oszczędność CPU);
/// zmiana jest zgłaszana wyłącznie, gdy faktycznie się coś zmieniło.
/// </summary>
public sealed class AudioMixerService : IMixerService
{
    private const int MaxIcons = 64;

    private sealed record Group(string Key, string Id, string Name, int Pid, int Volume, bool Muted, bool Active, bool IsSystem, string? ExePath);

    private readonly MMDeviceEnumerator _enumerator = new();
    private readonly ActivityLog? _log;
    private readonly object _lock = new();
    private readonly Dictionary<string, byte[]> _icons = new();
    private readonly Dictionary<string, string?> _iconIdByPath = new(StringComparer.OrdinalIgnoreCase);
    private Timer? _timer;
    private MixerState _state = MixerState.Empty;
    private string _signature = "";
    private int _busy;
    private bool _errorLogged;

    public event Action<MixerState>? Changed;

    public AudioMixerService(ActivityLog? log = null) => _log = log;

    public MixerState Get()
    {
        lock (_lock)
        {
            if (_timer is not null) return _state;
        }
        return Build(Scan()); // poza subskrypcją: jednorazowy odczyt (np. REST)
    }

    public void Start()
    {
        lock (_lock)
        {
            _timer ??= new Timer(_ => Tick(), null, 0, 500);
        }
    }

    public void Stop()
    {
        lock (_lock)
        {
            _timer?.Dispose();
            _timer = null;
            _signature = "";
            _state = MixerState.Empty;
        }
    }

    public byte[]? GetIcon(string iconId)
    {
        lock (_lock) return _icons.GetValueOrDefault(iconId);
    }

    public bool Set(string sessionId, int? level, bool? muted)
    {
        var found = false;
        try
        {
            Enumerate((s, key, _) =>
            {
                if (Id(key) != sessionId) return;
                found = true;
                var v = s.SimpleAudioVolume;
                if (level is { } l) v.Volume = Math.Clamp(l, 0, 100) / 100f;
                if (muted is { } m) v.Mute = m;
            });
        }
        catch (Exception ex)
        {
            Report($"Mikser: zmiana głośności nie powiodła się: {ex.Message}");
            return false;
        }
        if (found) Tick(force: true);
        return found;
    }

    private void Tick(bool force = false)
    {
        if (Interlocked.Exchange(ref _busy, 1) == 1) return;
        try
        {
            lock (_lock) { if (_timer is null && !force) return; }
            var state = Build(Scan());
            var sig = Signature(state);
            lock (_lock)
            {
                if (sig == _signature) return;
                _signature = sig;
                _state = state;
            }
            Changed?.Invoke(state);
        }
        finally
        {
            Interlocked.Exchange(ref _busy, 0);
        }
    }

    // ------------------------------------------------------------------ skanowanie sesji

    private static string Id(string key) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)))[..16].ToLowerInvariant();

    private static string Signature(MixerState s) =>
        string.Join('|', s.Sessions.Select(x => $"{x.Id}:{x.Volume}:{x.Muted}:{x.Active}:{x.IconId}:{x.Name}"));

    /// <summary>Przechodzi po sesjach domyślnego urządzenia; <paramref name="visit"/> dostaje sesję, klucz grupy i PID.</summary>
    private void Enumerate(Action<AudioSessionControl, string, uint> visit)
    {
        if (!_enumerator.HasDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia)) return;
        using var device = _enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
        var manager = device.AudioSessionManager;
        manager.RefreshSessions();
        var sessions = manager.Sessions;
        for (var i = 0; i < sessions.Count; i++)
        {
            var s = sessions[i];
            try
            {
                if (s.State == AudioSessionState.AudioSessionStateExpired) continue;
                var pid = s.GetProcessID;
                if (s.IsSystemSoundsSession) { visit(s, "system-sounds", pid); continue; }
                if (pid == 0) continue;
                var path = NativePipe.TryGetImagePath(pid);
                visit(s, path is not null ? "exe:" + path.ToLowerInvariant() : "pid:" + pid, pid);
            }
            catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or InvalidOperationException) { /* sesja zniknęła w trakcie */ }
            finally
            {
                // obiekt sesji trzyma uchwyty COM i rejestrację zdarzeń – bez zwolnienia rosną przy każdym odczycie (co 500 ms)
                try { s.Dispose(); } catch (Exception) { /* ignorujemy */ }
            }
        }
    }

    private List<Group> Scan()
    {
        var map = new Dictionary<string, (uint pid, float vol, bool allMuted, bool active, bool system, string? path)>();
        try
        {
            Enumerate((s, key, pid) =>
            {
                var v = s.SimpleAudioVolume;
                var vol = v.Volume;
                var muted = v.Mute;
                var active = s.State == AudioSessionState.AudioSessionStateActive;
                map[key] = map.TryGetValue(key, out var g)
                    ? (g.pid, Math.Max(g.vol, vol), g.allMuted && muted, g.active || active, g.system, g.path)
                    : (pid, vol, muted, active, key == "system-sounds", key.StartsWith("exe:") ? NativePipe.TryGetImagePath(pid) : null);
            });
            _errorLogged = false;
        }
        catch (Exception ex)
        {
            Report($"Mikser: nie można odczytać sesji audio: {ex.Message}");
            return [];
        }
        return map.Select(kv => new Group(kv.Key, Id(kv.Key), kv.Value.system ? "System sounds" : FriendlyName(kv.Value.path, (int)kv.Value.pid),
            (int)kv.Value.pid, (int)Math.Round(kv.Value.vol * 100), kv.Value.allMuted, kv.Value.active, kv.Value.system, kv.Value.path)).ToList();
    }

    private MixerState Build(List<Group> groups)
    {
        var sessions = groups
            .OrderByDescending(g => g.Active)
            .ThenBy(g => g.IsSystem)
            .ThenBy(g => g.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(g => new MixerSession(g.Id, g.Name, g.Pid, g.Volume, g.Muted, g.Active, g.IsSystem, g.IsSystem ? null : IconFor(g.ExePath)))
            .ToArray();
        return new MixerState(sessions);
    }

    // Nazwa programu z zasobów pliku EXE nie zmienia się w trakcie działania – odczyt (kosztowny) wykonujemy raz na ścieżkę.
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, string> _nameByPath = new(StringComparer.OrdinalIgnoreCase);

    private string FriendlyName(string? path, int pid)
    {
        try
        {
            if (path is not null)
            {
                if (_nameByPath.TryGetValue(path, out var cached)) return cached;
                var info = FileVersionInfo.GetVersionInfo(path);
                var name = !string.IsNullOrWhiteSpace(info.FileDescription) ? info.FileDescription.Trim()
                    : !string.IsNullOrWhiteSpace(info.ProductName) ? info.ProductName.Trim()
                    : Path.GetFileNameWithoutExtension(path);
                if (_nameByPath.Count < 256) _nameByPath[path] = name;
                return name;
            }
            using var process = Process.GetProcessById(pid);
            return process.ProcessName;
        }
        catch (Exception)
        {
            return $"PID {pid}";
        }
    }

    private string? IconFor(string? path)
    {
        if (path is null) return null;
        lock (_lock)
        {
            if (_iconIdByPath.TryGetValue(path, out var cached)) return cached;
        }
        string? id = null;
        try
        {
            using var icon = Icon.ExtractAssociatedIcon(path);
            if (icon is not null)
            {
                using var source = icon.ToBitmap();
                using var bmp = new Bitmap(source, new Size(48, 48));
                using var ms = new MemoryStream();
                bmp.Save(ms, ImageFormat.Png);
                var bytes = ms.ToArray();
                id = Convert.ToHexString(SHA256.HashData(bytes))[..32].ToLowerInvariant();
                lock (_lock)
                {
                    if (_icons.Count >= MaxIcons) _icons.Clear();
                    _icons[id] = bytes;
                }
            }
        }
        catch (Exception) { /* ikona jest opcjonalna */ }
        lock (_lock) _iconIdByPath[path] = id;
        return id;
    }

    private void Report(string message)
    {
        if (_errorLogged) return;
        _errorLogged = true;
        _log?.Add(LogCategory.Error, message);
    }

    public void Dispose()
    {
        Stop();
        _enumerator.Dispose();
    }
}
