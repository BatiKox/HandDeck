using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace HandDeck.Core.Network;

public enum ConnectionKind { Wifi, Ethernet, UsbTether, Other }

public sealed record LocalEndpoint(IPAddress Address, int PrefixLength, string InterfaceName, string Description, ConnectionKind Kind)
{
    public bool Contains(IPAddress other)
    {
        if (other.IsIPv4MappedToIPv6) other = other.MapToIPv4();
        if (other.AddressFamily != Address.AddressFamily) return false;
        var a = Address.GetAddressBytes();
        var b = other.GetAddressBytes();
        var bits = PrefixLength;
        for (var i = 0; i < a.Length && bits > 0; i++, bits -= 8)
        {
            var mask = bits >= 8 ? 0xFF : 0xFF << (8 - bits) & 0xFF;
            if ((a[i] & mask) != (b[i] & mask)) return false;
        }
        return true;
    }
}

/// <summary>Lokalne adresy IPv4 komputera wraz z klasyfikacją medium (Wi-Fi / Ethernet / USB tethering).</summary>
public static class NetworkInfo
{
    private static readonly string[] UsbMarkers = ["rndis", "remote ndis", "android", "ncm", "usb ethernet/rndis"];

    public static IReadOnlyList<LocalEndpoint> GetEndpoints()
    {
        var result = new List<LocalEndpoint>();
        foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (nic.OperationalStatus != OperationalStatus.Up || nic.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
            foreach (var ua in nic.GetIPProperties().UnicastAddresses)
            {
                if (ua.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                var ip = ua.Address;
                if (!Security.LanFilter.IsAllowed(ip) || IPAddress.IsLoopback(ip)) continue;
                if (ip.GetAddressBytes() is [169, 254, ..]) continue; // APIPA – nieprzydatne
                result.Add(new LocalEndpoint(ip, ua.PrefixLength, nic.Name, nic.Description, Classify(nic, ip)));
            }
        }
        return result;
    }

    public static ConnectionKind Classify(NetworkInterface nic, IPAddress ip)
    {
        var text = (nic.Description + " " + nic.Name).ToLowerInvariant();
        if (UsbMarkers.Any(text.Contains)) return ConnectionKind.UsbTether;
        if (ip.GetAddressBytes() is [192, 168, 42, ..]) return ConnectionKind.UsbTether; // domyślna podsieć Android USB tethering
        return nic.NetworkInterfaceType switch
        {
            NetworkInterfaceType.Wireless80211 => ConnectionKind.Wifi,
            NetworkInterfaceType.Ethernet or NetworkInterfaceType.GigabitEthernet => ConnectionKind.Ethernet,
            _ => ConnectionKind.Other,
        };
    }

    /// <summary>Rodzaj połączenia na podstawie lokalnego adresu, na którym serwer przyjął połączenie.</summary>
    public static ConnectionKind KindOfLocalAddress(IPAddress? local, IReadOnlyList<LocalEndpoint>? endpoints = null)
    {
        if (local is null) return ConnectionKind.Other;
        if (local.IsIPv4MappedToIPv6) local = local.MapToIPv4();
        endpoints ??= GetEndpoints();
        return endpoints.FirstOrDefault(e => e.Address.Equals(local))?.Kind ?? ConnectionKind.Other;
    }
}
