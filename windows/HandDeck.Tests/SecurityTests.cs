using System.Net;
using System.Text.Json;
using HandDeck.Core.Protocol;
using HandDeck.Core.Security;

namespace HandDeck.Tests;

public sealed class FakeTime : TimeProvider
{
    private DateTimeOffset _now = new(2026, 12, 5, 12, 0, 0, TimeSpan.Zero);
    private long _ticks;
    public override DateTimeOffset GetUtcNow() => _now;
    public override long GetTimestamp() => _ticks;
    public override long TimestampFrequency => 1000;
    public void Advance(TimeSpan d) { _now += d; _ticks += (long)d.TotalMilliseconds; }
}

public class PairingTests
{
    private const string Fp = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";

    private static (PairingService svc, DeviceRegistry reg, FakeTime time) Create()
    {
        var time = new FakeTime();
        var reg = new DeviceRegistry(null, new NullSecretProtector(), time);
        return (new PairingService(reg, Fp, time), reg, time);
    }

    private static PairRequest Req(string code, string nonce = "nonce-12345678", string id = "device-12345678", string fp = Fp) =>
        new(id, "Telefon", nonce, PairingService.ComputeProof(code, fp, nonce, id));

    [Fact]
    public void SharedTestVector_MatchesProof()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText("test-vectors.json"));
        var v = doc.RootElement.GetProperty("pairProof");
        var proof = PairingService.ComputeProof(v.GetProperty("code").GetString()!, v.GetProperty("fingerprint").GetString()!,
            v.GetProperty("clientNonce").GetString()!, v.GetProperty("deviceId").GetString()!);
        Assert.Equal(v.GetProperty("proof").GetString(), proof);
        var t = doc.RootElement.GetProperty("tokenHash");
        Assert.Equal(t.GetProperty("sha256").GetString(), TokenHasher.Hash(t.GetProperty("token").GetString()!));
    }

    [Fact]
    public void PairingUri_MatchesVector()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText("test-vectors.json"));
        var v = doc.RootElement.GetProperty("pairingUri");
        var uri = PairingUri.Build("srv-1", "PC Biuro", [IPAddress.Parse("192.168.1.10"), IPAddress.Parse("192.168.42.20")], 47800, Fp, "ABCD-EFGH-JKLM-NPQR");
        Assert.Equal(v.GetProperty("uri").GetString(), uri);
    }

    [Fact]
    public void ValidProof_PairsAndConsumesCode()
    {
        var (svc, reg, _) = Create();
        var offer = svc.Issue();
        var outcome = svc.Redeem(Req(offer.Code));
        Assert.Equal(PairingResult.Ok, outcome.Result);
        Assert.NotNull(reg.Authenticate(outcome.Token));
        Assert.Equal(PairingResult.NoActiveCode, svc.Redeem(Req(offer.Code, "nonce-87654321")).Result);
    }

    [Fact]
    public void CodeHas80Bits_AndNormalizes()
    {
        var (svc, _, _) = Create();
        var offer = svc.Issue();
        var normalized = PairingService.Normalize(offer.Code.ToLowerInvariant());
        Assert.Equal(PairingService.CodeLength, normalized.Length);
        Assert.All(normalized, c => Assert.Contains(c, PairingService.Alphabet));
    }

    [Fact]
    public void WrongFingerprint_IsRejected_AsMitmWould()
    {
        var (svc, reg, _) = Create();
        var offer = svc.Issue();
        var outcome = svc.Redeem(Req(offer.Code, fp: new string('a', 64)));
        Assert.Equal(PairingResult.InvalidProof, outcome.Result);
        Assert.Empty(reg.List());
    }

    [Fact]
    public void ExpiredCode_IsRejected()
    {
        var (svc, _, time) = Create();
        var offer = svc.Issue();
        time.Advance(TimeSpan.FromMinutes(2) + TimeSpan.FromSeconds(1));
        Assert.Equal(PairingResult.Expired, svc.Redeem(Req(offer.Code)).Result);
        Assert.False(svc.IsActive);
    }

    [Fact]
    public void TooManyFailures_InvalidatesCode()
    {
        var (svc, _, _) = Create();
        var offer = svc.Issue();
        for (var i = 0; i < PairingService.MaxFailures; i++)
            Assert.Equal(PairingResult.InvalidProof, svc.Redeem(Req("AAAAAAAAAAAAAAAA")).Result);
        Assert.Equal(PairingResult.NoActiveCode, svc.Redeem(Req(offer.Code)).Result);
    }

    [Theory]
    [InlineData("short", "Telefon", "nonce-12345678")]
    [InlineData("device-12345678", "", "nonce-12345678")]
    [InlineData("device-12345678", "Telefon", "bad nonce!")]
    [InlineData("dev ice;drop", "Telefon", "nonce-12345678")]
    public void InvalidInput_IsRejected(string id, string name, string nonce)
    {
        var (svc, _, _) = Create();
        svc.Issue();
        Assert.Equal(PairingResult.InvalidInput, svc.Redeem(new PairRequest(id, name, nonce, new string('0', 64))).Result);
    }
}

public class RegistryTests
{
    [Fact]
    public void RevokedToken_NoLongerAuthenticates_AndHashOnlyStored()
    {
        var reg = new DeviceRegistry(null, new NullSecretProtector());
        var token = reg.Pair("device-12345678", "Tel");
        Assert.NotNull(reg.Authenticate(token));
        Assert.DoesNotContain(token, reg.List()[0].TokenHash);
        Assert.True(reg.Revoke("device-12345678"));
        Assert.Null(reg.Authenticate(token));
    }

    [Fact]
    public void PersistsAndReloads()
    {
        var path = Path.Combine(Path.GetTempPath(), "dd-test-" + Guid.NewGuid() + ".bin");
        try
        {
            var token = new DeviceRegistry(path, new NullSecretProtector()).Pair("device-12345678", "Tel");
            Assert.NotNull(new DeviceRegistry(path, new NullSecretProtector()).Authenticate(token));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Permissions_AreFilteredToKnownValues()
    {
        var reg = new DeviceRegistry(null, new NullSecretProtector());
        reg.Pair("device-12345678", "Tel");
        reg.SetPermissions("device-12345678", ["volume", "root", "volume"]);
        Assert.Equal(["volume"], reg.Get("device-12345678")!.Permissions);
    }

    [Fact]
    public void Repairing_ReplacesOldToken()
    {
        var reg = new DeviceRegistry(null, new NullSecretProtector());
        var t1 = reg.Pair("device-12345678", "Tel");
        var t2 = reg.Pair("device-12345678", "Tel");
        Assert.Null(reg.Authenticate(t1));
        Assert.NotNull(reg.Authenticate(t2));
    }
}

public class GuardTests
{
    [Fact]
    public void RateLimiter_BlocksAboveLimit_AndRecovers()
    {
        var time = new FakeTime();
        var rl = new RateLimiter(time);
        for (var i = 0; i < 3; i++) Assert.True(rl.TryAcquire("k", 3, TimeSpan.FromSeconds(10)));
        Assert.False(rl.TryAcquire("k", 3, TimeSpan.FromSeconds(10)));
        time.Advance(TimeSpan.FromSeconds(11));
        Assert.True(rl.TryAcquire("k", 3, TimeSpan.FromSeconds(10)));
    }

    [Fact]
    public void RateLimiter_Block_ExpiresAfterDuration()
    {
        var time = new FakeTime();
        var rl = new RateLimiter(time);
        rl.Block("ip", TimeSpan.FromMinutes(5));
        Assert.True(rl.IsBlocked("ip"));
        Assert.False(rl.TryAcquire("ip", 10, TimeSpan.FromSeconds(1)));
        time.Advance(TimeSpan.FromMinutes(5) + TimeSpan.FromSeconds(1));
        Assert.False(rl.IsBlocked("ip"));
    }

    [Fact]
    public void ReplayGuard_RejectsReuseStaleAndMalformed()
    {
        var time = new FakeTime();
        var g = new ReplayGuard(time);
        var now = time.GetUtcNow().ToUnixTimeMilliseconds().ToString();
        Assert.Equal(ReplayGuard.Result.Ok, g.Check("d", "nonce-0001", now));
        Assert.Equal(ReplayGuard.Result.Replayed, g.Check("d", "nonce-0001", now));
        Assert.Equal(ReplayGuard.Result.Ok, g.Check("other", "nonce-0001", now));
        Assert.Equal(ReplayGuard.Result.Stale, g.Check("d", "nonce-0002", (time.GetUtcNow().ToUnixTimeMilliseconds() - 60_000).ToString()));
        Assert.Equal(ReplayGuard.Result.BadFormat, g.Check("d", "x", now));
        Assert.Equal(ReplayGuard.Result.BadFormat, g.Check("d", "nonce 0003!", now));
        Assert.Equal(ReplayGuard.Result.BadFormat, g.Check("d", "nonce-0004", "abc"));
    }

    [Theory]
    [InlineData("192.168.1.5", true)]
    [InlineData("10.1.2.3", true)]
    [InlineData("172.16.0.1", true)]
    [InlineData("172.32.0.1", false)]
    [InlineData("127.0.0.1", true)]
    [InlineData("8.8.8.8", false)]
    [InlineData("169.254.3.4", true)]
    [InlineData("::1", true)]
    [InlineData("fe80::1", true)]
    [InlineData("fd00::1", true)]
    [InlineData("2001:4860:4860::8888", false)]
    [InlineData("::ffff:192.168.1.9", true)]
    [InlineData("::ffff:8.8.8.8", false)]
    public void LanFilter_AllowsOnlyLocalNetworks(string ip, bool expected) =>
        Assert.Equal(expected, LanFilter.IsAllowed(IPAddress.Parse(ip)));

    [Fact]
    public void Tokens_AreUniqueAnd256Bit()
    {
        var a = TokenHasher.NewToken();
        Assert.NotEqual(a, TokenHasher.NewToken());
        Assert.True(a.Length >= 43);
    }
}

public class CertificateTests
{
    [Fact]
    public void Certificate_IsCreatedPersistedAndReloadedWithSameFingerprint()
    {
        var path = Path.Combine(Path.GetTempPath(), "dd-cert-" + Guid.NewGuid() + ".bin");
        try
        {
            var a = CertificateService.LoadOrCreate(path, new NullSecretProtector(), "TEST");
            var b = CertificateService.LoadOrCreate(path, new NullSecretProtector(), "TEST");
            Assert.Equal(a.Fingerprint, b.Fingerprint);
            Assert.Equal(64, a.Fingerprint.Length);
            Assert.True(a.Certificate.HasPrivateKey);
        }
        finally { File.Delete(path); }
    }
}
