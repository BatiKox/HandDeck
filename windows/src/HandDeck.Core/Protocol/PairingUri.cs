using System.Net;

namespace HandDeck.Core.Protocol;

/// <summary>Zawartość kodu QR: handdeck://pair?v=1&amp;id=..&amp;n=..&amp;a=ip1,ip2&amp;p=port&amp;fp=..&amp;c=KOD</summary>
public static class PairingUri
{
    public static string Build(string serverId, string name, IEnumerable<IPAddress> addresses, int port, string fingerprint, string code)
    {
        var a = string.Join(',', addresses.Select(x => x.ToString()));
        return $"handdeck://pair?v={ProtocolConstants.Version}&id={Uri.EscapeDataString(serverId)}&n={Uri.EscapeDataString(name)}" +
               $"&a={Uri.EscapeDataString(a)}&p={port}&fp={fingerprint}&c={Security.PairingService.Normalize(code)}";
    }
}
