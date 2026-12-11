using System.Text.Json;
using HandDeck.Core.Protocol;

namespace HandDeck.Core.Security;

public sealed class PairedDevice
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    /// <summary>SHA-256 tokenu (hex). Sam token nie jest przechowywany po stronie komputera.</summary>
    public string TokenHash { get; set; } = "";
    public DateTimeOffset PairedAt { get; set; }
    public DateTimeOffset? LastSeen { get; set; }
    public string? LastAddress { get; set; }
    public List<string> Permissions { get; set; } = [];
}

/// <summary>Rejestr sparowanych urządzeń. Plik jest chroniony przez <see cref="ISecretProtector"/> (DPAPI).</summary>
public sealed class DeviceRegistry
{
    private readonly string? _path;
    private readonly ISecretProtector _protector;
    private readonly TimeProvider _time;
    private readonly object _lock = new();
    private readonly Dictionary<string, PairedDevice> _byId = new();
    private readonly Dictionary<string, string> _idByTokenHash = new();

    public event Action? Changed;
    public event Action<PairedDevice>? Revoked;

    public DeviceRegistry(string? path, ISecretProtector protector, TimeProvider? time = null)
    {
        _path = path;
        _protector = protector;
        _time = time ?? TimeProvider.System;
        Load();
    }

    public IReadOnlyList<PairedDevice> List()
    {
        lock (_lock) return _byId.Values.OrderBy(d => d.PairedAt).ToList();
    }

    public PairedDevice? Get(string id)
    {
        lock (_lock) return _byId.GetValueOrDefault(id);
    }

    /// <summary>Rejestruje (lub ponownie paruje) urządzenie i zwraca nowy token jawny – jedyny raz.</summary>
    public string Pair(string deviceId, string deviceName)
    {
        var token = TokenHasher.NewToken();
        lock (_lock)
        {
            if (_byId.TryGetValue(deviceId, out var old)) _idByTokenHash.Remove(old.TokenHash);
            var dev = new PairedDevice
            {
                Id = deviceId,
                Name = deviceName,
                TokenHash = TokenHasher.Hash(token),
                PairedAt = _time.GetUtcNow(),
                Permissions = [.. Permissions.Default],
            };
            if (old is not null) dev.Permissions = old.Permissions;
            _byId[deviceId] = dev;
            _idByTokenHash[dev.TokenHash] = deviceId;
            Save();
        }
        Changed?.Invoke();
        return token;
    }

    public PairedDevice? Authenticate(string? token, string? remoteAddress = null)
    {
        if (string.IsNullOrEmpty(token) || token.Length > 128) return null;
        var hash = TokenHasher.Hash(token);
        lock (_lock)
        {
            if (!_idByTokenHash.TryGetValue(hash, out var id) || !_byId.TryGetValue(id, out var dev)) return null;
            dev.LastSeen = _time.GetUtcNow();
            dev.LastAddress = remoteAddress;
            return dev;
        }
    }

    public bool Revoke(string deviceId)
    {
        PairedDevice? dev;
        lock (_lock)
        {
            if (!_byId.Remove(deviceId, out dev)) return false;
            _idByTokenHash.Remove(dev.TokenHash);
            Save();
        }
        Revoked?.Invoke(dev);
        Changed?.Invoke();
        return true;
    }

    public bool SetPermissions(string deviceId, IEnumerable<string> permissions)
    {
        lock (_lock)
        {
            if (!_byId.TryGetValue(deviceId, out var dev)) return false;
            dev.Permissions = permissions.Where(p => Permissions.All.Contains(p)).Distinct().ToList();
            Save();
        }
        Changed?.Invoke();
        return true;
    }

    private void Load()
    {
        if (_path is null || !File.Exists(_path)) return;
        try
        {
            var json = _protector.Unprotect(File.ReadAllBytes(_path));
            var list = JsonSerializer.Deserialize<List<PairedDevice>>(json, Json.Options) ?? [];
            foreach (var d in list)
            {
                if (string.IsNullOrEmpty(d.Id) || string.IsNullOrEmpty(d.TokenHash)) continue;
                _byId[d.Id] = d;
                _idByTokenHash[d.TokenHash] = d.Id;
            }
        }
        catch (Exception ex) when (ex is IOException or JsonException or System.Security.Cryptography.CryptographicException)
        {
            // Uszkodzony rejestr: zaczynamy od pustego (urządzenia trzeba sparować ponownie).
            File.Move(_path, _path + ".corrupt", true);
        }
    }

    private void Save()
    {
        if (_path is null) return;
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        var data = _protector.Protect(JsonSerializer.SerializeToUtf8Bytes(_byId.Values.ToList(), Json.Options));
        var tmp = _path + ".tmp";
        File.WriteAllBytes(tmp, data);
        File.Move(tmp, _path, true);
    }
}
