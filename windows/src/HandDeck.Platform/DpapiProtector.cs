using System.Security.Cryptography;
using HandDeck.Core.Security;

namespace HandDeck.Platform;

/// <summary>Windows DPAPI (zakres CurrentUser) – dane odszyfruje tylko to samo konto Windows na tym komputerze.</summary>
public sealed class DpapiProtector : ISecretProtector
{
    private static readonly byte[] Entropy = "HandDeck.v1"u8.ToArray();

    public byte[] Protect(byte[] data) => ProtectedData.Protect(data, Entropy, DataProtectionScope.CurrentUser);

    public byte[] Unprotect(byte[] data) => ProtectedData.Unprotect(data, Entropy, DataProtectionScope.CurrentUser);
}
