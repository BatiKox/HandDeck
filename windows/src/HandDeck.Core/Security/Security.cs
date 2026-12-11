using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;

namespace HandDeck.Core.Security;

/// <summary>Ochrona danych w spoczynku (DPAPI w warstwie Platform; w testach wersja bez szyfrowania).</summary>
public interface ISecretProtector
{
    byte[] Protect(byte[] data);
    byte[] Unprotect(byte[] data);
}

public sealed class NullSecretProtector : ISecretProtector
{
    public byte[] Protect(byte[] data) => data;
    public byte[] Unprotect(byte[] data) => data;
}

public static class Hex
{
    public static string Encode(ReadOnlySpan<byte> data) => Convert.ToHexString(data).ToLowerInvariant();
}

public static class TokenHasher
{
    public static string NewToken() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
        .Replace('+', '-').Replace('/', '_').TrimEnd('=');

    public static string Hash(string token) => Hex.Encode(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}

/// <summary>Dopuszcza wyłącznie adresy sieci lokalnej (RFC1918, link-local, loopback, ULA IPv6).</summary>
public static class LanFilter
{
    public static bool IsAllowed(IPAddress? address)
    {
        if (address is null) return false;
        if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
        if (IPAddress.IsLoopback(address)) return true;
        if (address.AddressFamily == AddressFamily.InterNetwork)
        {
            var b = address.GetAddressBytes();
            return b[0] == 10
                || (b[0] == 172 && b[1] is >= 16 and <= 31)
                || (b[0] == 192 && b[1] == 168)
                || (b[0] == 169 && b[1] == 254);
        }
        if (address.AddressFamily == AddressFamily.InterNetworkV6)
        {
            if (address.IsIPv6LinkLocal) return true;
            var b = address.GetAddressBytes();
            return (b[0] & 0xFE) == 0xFC; // fc00::/7
        }
        return false;
    }
}

/// <summary>Rate limiting (okno przesuwne) z możliwością czasowej blokady klucza.</summary>
public sealed class RateLimiter(TimeProvider? time = null)
{
    private readonly TimeProvider _time = time ?? TimeProvider.System;
    private readonly Dictionary<string, Queue<long>> _hits = new();
    private readonly Dictionary<string, long> _blocked = new();
    private readonly object _lock = new();

    private long Now => _time.GetTimestamp() * 1000 / _time.TimestampFrequency;

    /// <summary>Zwraca true, gdy żądanie mieści się w limicie (i je zalicza).</summary>
    public bool TryAcquire(string key, int limit, TimeSpan window)
    {
        lock (_lock)
        {
            var now = Now;
            if (_blocked.TryGetValue(key, out var until))
            {
                if (now < until) return false;
                _blocked.Remove(key);
            }
            if (!_hits.TryGetValue(key, out var q)) _hits[key] = q = new Queue<long>();
            var cutoff = now - (long)window.TotalMilliseconds;
            while (q.Count > 0 && q.Peek() <= cutoff) q.Dequeue();
            if (q.Count >= limit) return false;
            q.Enqueue(now);
            if (_hits.Count > 2048) Purge(now);
            return true;
        }
    }

    public void Block(string key, TimeSpan duration)
    {
        lock (_lock) _blocked[key] = Now + (long)duration.TotalMilliseconds;
    }

    public bool IsBlocked(string key)
    {
        lock (_lock) return _blocked.TryGetValue(key, out var u) && Now < u;
    }

    private void Purge(long now)
    {
        foreach (var k in _hits.Where(p => p.Value.Count == 0 || p.Value.Peek() < now - 600_000).Select(p => p.Key).ToList())
            _hits.Remove(k);
    }
}

/// <summary>Zabezpieczenie przed powtórzeniem żądań wrażliwych: okno czasowe + jednorazowy nonce.</summary>
public sealed class ReplayGuard(TimeProvider? time = null, int windowSeconds = 30)
{
    private readonly TimeProvider _time = time ?? TimeProvider.System;
    private readonly ConcurrentDictionary<string, long> _seen = new();
    private long _lastPurge;

    public enum Result { Ok, BadFormat, Stale, Replayed }

    public Result Check(string deviceId, string? nonce, string? timestampMs)
    {
        if (string.IsNullOrEmpty(nonce) || nonce.Length is < 8 or > 64 || !nonce.All(IsNonceChar)) return Result.BadFormat;
        if (!long.TryParse(timestampMs, out var ts)) return Result.BadFormat;
        var now = _time.GetUtcNow().ToUnixTimeMilliseconds();
        if (Math.Abs(now - ts) > windowSeconds * 1000L) return Result.Stale;
        Purge(now);
        return _seen.TryAdd(deviceId + "|" + nonce, now + windowSeconds * 2000L) ? Result.Ok : Result.Replayed;
    }

    private static bool IsNonceChar(char c) => char.IsAsciiLetterOrDigit(c) || c is '-' or '_';

    private void Purge(long now)
    {
        if (now - _lastPurge < 10_000) return;
        _lastPurge = now;
        foreach (var p in _seen) if (p.Value < now) _seen.TryRemove(p.Key, out _);
    }
}

public sealed record CertificateBundle(X509Certificate2 Certificate, string Fingerprint);

/// <summary>Certyfikat TLS serwera: self-signed ECDSA P-256, zapisany w pliku chronionym DPAPI.</summary>
public static class CertificateService
{
    public static CertificateBundle LoadOrCreate(string? path, ISecretProtector protector, string computerName)
    {
        if (path is not null && File.Exists(path))
        {
            try
            {
                var pfx = protector.Unprotect(File.ReadAllBytes(path));
                var loaded = X509CertificateLoader.LoadPkcs12(pfx, null);
                if (loaded.NotAfter > DateTime.Now.AddDays(30)) return Wrap(loaded);
                loaded.Dispose();
            }
            catch (CryptographicException) { /* uszkodzony plik – wygeneruj nowy certyfikat */ }
            catch (IOException) { }
        }

        var pfxBytes = CreatePfx(computerName);
        if (path is not null)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, protector.Protect(pfxBytes));
        }
        return Wrap(X509CertificateLoader.LoadPkcs12(pfxBytes, null));
    }

    public static X509Certificate2 Create(string computerName) => X509CertificateLoader.LoadPkcs12(CreatePfx(computerName), null);

    private static byte[] CreatePfx(string computerName)
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var req = new CertificateRequest($"CN=HandDeck ({computerName})", key, HashAlgorithmName.SHA256);
        req.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
        req.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature, true));
        req.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid("1.3.6.1.5.5.7.3.1")], false));
        var san = new SubjectAlternativeNameBuilder();
        san.AddDnsName("handdeck.local");
        san.AddDnsName("localhost");
        req.CertificateExtensions.Add(san.Build());
        using var self = req.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(10));
        // Eksport do PFX i ponowny import – wymagane, by SChannel (Kestrel) mógł użyć klucza.
        return self.Export(X509ContentType.Pfx);
    }

    private static CertificateBundle Wrap(X509Certificate2 c) => new(c, Fingerprint(c));

    public static string Fingerprint(X509Certificate c) => Hex.Encode(SHA256.HashData(c.GetRawCertData()));
}
