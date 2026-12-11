using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using HandDeck.Core.Protocol;

namespace HandDeck.Core.Security;

public sealed record PairingOffer(string Code, DateTimeOffset ExpiresAt);

public enum PairingResult { Ok, NoActiveCode, Expired, InvalidProof, TooManyAttempts, InvalidInput }

public sealed record PairingOutcome(PairingResult Result, string? Token = null);

/// <summary>
/// Parowanie: jednorazowy sekret 80-bit (TTL, limit błędnych prób). Klient udowadnia znajomość sekretu przez
/// HMAC-SHA256(sekret, kontekst|odcisk certyfikatu widziany przez klienta|nonce|deviceId) – sekret nie jest przesyłany,
/// a podstawiony certyfikat (MITM) powoduje niezgodność dowodu.
/// </summary>
public sealed partial class PairingService
{
    public const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    public const int CodeLength = 16;
    public const int MaxFailures = 5;

    private readonly DeviceRegistry _registry;
    private readonly string _fingerprint;
    private readonly TimeProvider _time;
    private readonly TimeSpan _ttl;
    private readonly object _lock = new();
    private string? _code;
    private DateTimeOffset _expires;
    private int _failures;

    public PairingService(DeviceRegistry registry, string serverFingerprint, TimeProvider? time = null, TimeSpan? ttl = null)
    {
        _registry = registry;
        _fingerprint = serverFingerprint;
        _time = time ?? TimeProvider.System;
        _ttl = ttl ?? TimeSpan.FromMinutes(2);
    }

    public event Action? OfferChanged;

    public bool IsActive
    {
        get { lock (_lock) return _code is not null && _time.GetUtcNow() < _expires; }
    }

    public PairingOffer Issue()
    {
        PairingOffer offer;
        lock (_lock)
        {
            var chars = new char[CodeLength];
            for (var i = 0; i < chars.Length; i++) chars[i] = Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)];
            _code = new string(chars);
            _expires = _time.GetUtcNow() + _ttl;
            _failures = 0;
            offer = new PairingOffer(Format(_code), _expires);
        }
        OfferChanged?.Invoke();
        return offer;
    }

    public void Cancel()
    {
        lock (_lock) { _code = null; }
        OfferChanged?.Invoke();
    }

    public PairingOffer? Current
    {
        get { lock (_lock) return _code is not null && _time.GetUtcNow() < _expires ? new PairingOffer(Format(_code), _expires) : null; }
    }

    public static string Format(string code) => string.Join('-', Enumerable.Range(0, CodeLength / 4).Select(i => code.Substring(i * 4, 4)));

    public static string Normalize(string code) => new(code.Where(char.IsAsciiLetterOrDigit).Select(char.ToUpperInvariant).ToArray());

    /// <summary>Wylicza dowód parowania – wspólne dla serwera, klientów testowych i wektorów testowych.</summary>
    public static string ComputeProof(string code, string fingerprint, string clientNonce, string deviceId)
    {
        var key = Encoding.UTF8.GetBytes(Normalize(code));
        var data = Encoding.UTF8.GetBytes($"{ProtocolConstants.PairContext}|{fingerprint}|{clientNonce}|{deviceId}");
        return Hex.Encode(HMACSHA256.HashData(key, data));
    }

    public PairingOutcome Redeem(PairRequest req)
    {
        if (!IsValidId(req.DeviceId) || string.IsNullOrWhiteSpace(req.DeviceName) || req.DeviceName.Length > 64
            || req.ClientNonce is null || req.ClientNonce.Length is < 8 or > 64 || !req.ClientNonce.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_')
            || req.Proof is null || req.Proof.Length != 64)
            return new PairingOutcome(PairingResult.InvalidInput);

        lock (_lock)
        {
            if (_code is null) return new PairingOutcome(PairingResult.NoActiveCode);
            if (_time.GetUtcNow() >= _expires) { _code = null; return new PairingOutcome(PairingResult.Expired); }
            if (_failures >= MaxFailures) { _code = null; return new PairingOutcome(PairingResult.TooManyAttempts); }

            var expected = ComputeProof(_code, _fingerprint, req.ClientNonce, req.DeviceId);
            var ok = CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(expected), Encoding.ASCII.GetBytes(req.Proof.ToLowerInvariant()));
            if (!ok)
            {
                if (++_failures >= MaxFailures) _code = null;
                return new PairingOutcome(PairingResult.InvalidProof);
            }
            _code = null; // kod jednorazowy
        }

        var token = _registry.Pair(req.DeviceId, req.DeviceName.Trim());
        OfferChanged?.Invoke();
        return new PairingOutcome(PairingResult.Ok, token);
    }

    public static bool IsValidId(string? id) => id is { Length: >= 8 and <= 64 } && IdRegex().IsMatch(id);

    [GeneratedRegex("^[A-Za-z0-9_-]+$")]
    private static partial Regex IdRegex();
}
