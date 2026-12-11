using System.ComponentModel;
using System.Diagnostics;
using HandDeck.Core.Network;
using Microsoft.Win32;

namespace HandDeck.Platform;

/// <summary>Autostart po zalogowaniu (HKCU\...\Run – bez uprawnień administratora).</summary>
public static class AutostartService
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "HandDeck";

    public static bool IsEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey);
        return key?.GetValue(ValueName) is string;
    }

    public static void Set(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        if (enabled)
        {
            var exe = Environment.ProcessPath ?? throw new InvalidOperationException("Nieznana ścieżka pliku wykonywalnego.");
            key.SetValue(ValueName, $"\"{exe}\" --background");
        }
        else key.DeleteValue(ValueName, false);
    }
}

public enum FirewallResult { Applied, Cancelled, Failed }

/// <summary>
/// Reguły zapory Windows: ruch przychodzący tylko z lokalnej podsieci i tylko w profilu Private; osobna reguła dla
/// podsieci USB tethering (sieć RNDIS bywa klasyfikowana jako Public) – ograniczona do wykrytego zakresu adresów.
/// Tworzenie reguł wymaga administratora, dlatego wykonywane jest jednorazowo, po zgodzie UAC, w osobnym procesie netsh.
/// </summary>
public static class FirewallService
{
    private const string RuleName = "HandDeck";

    public static bool IsRulePresent()
    {
        try
        {
            using var p = Process.Start(new ProcessStartInfo("netsh", $"advfirewall firewall show rule name=\"{RuleName}\"")
            {
                CreateNoWindow = true,
                UseShellExecute = false,
                RedirectStandardOutput = true,
            });
            p!.StandardOutput.ReadToEnd();
            p.WaitForExit(5000);
            return p.ExitCode == 0;
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException) { return false; }
    }

    public static string BuildCommands(int tcpPort, int udpPort, string? exePath, IEnumerable<LocalEndpoint> usbEndpoints)
    {
        var prog = exePath is not null && !exePath.Contains('"') ? $" program=\"{exePath}\"" : "";
        var cmds = new List<string>
        {
            $"netsh advfirewall firewall delete rule name=\"{RuleName}\"",
            $"netsh advfirewall firewall delete rule name=\"{RuleName} USB\"",
            $"netsh advfirewall firewall add rule name=\"{RuleName}\" dir=in action=allow protocol=TCP localport={tcpPort} profile=private remoteip=localsubnet{prog}",
            $"netsh advfirewall firewall add rule name=\"{RuleName}\" dir=in action=allow protocol=UDP localport={udpPort} profile=private remoteip=localsubnet{prog}",
        };
        foreach (var e in usbEndpoints.DistinctBy(e => Subnet(e)))
        {
            var net = Subnet(e);
            cmds.Add($"netsh advfirewall firewall add rule name=\"{RuleName} USB\" dir=in action=allow protocol=TCP localport={tcpPort} profile=public remoteip={net}{prog}");
            cmds.Add($"netsh advfirewall firewall add rule name=\"{RuleName} USB\" dir=in action=allow protocol=UDP localport={udpPort} profile=public remoteip={net}{prog}");
        }
        return string.Join(" & ", cmds);
    }

    private static string Subnet(LocalEndpoint e)
    {
        var bytes = e.Address.GetAddressBytes();
        var bits = e.PrefixLength;
        for (var i = 0; i < 4; i++)
        {
            var mask = bits >= 8 ? 0xFF : bits <= 0 ? 0 : (0xFF << (8 - bits)) & 0xFF;
            bytes[i] &= (byte)mask;
            bits -= 8;
        }
        return $"{new System.Net.IPAddress(bytes)}/{e.PrefixLength}";
    }

    public static FirewallResult Apply(int tcpPort, int udpPort)
    {
        var usb = NetworkInfo.GetEndpoints().Where(e => e.Kind == ConnectionKind.UsbTether);
        var cmd = BuildCommands(tcpPort, udpPort, Environment.ProcessPath, usb);
        try
        {
            using var p = Process.Start(new ProcessStartInfo("cmd.exe", "/c " + cmd)
            {
                Verb = "runas",
                UseShellExecute = true,
                WindowStyle = ProcessWindowStyle.Hidden,
            });
            p?.WaitForExit(30_000);
            return IsRulePresent() ? FirewallResult.Applied : FirewallResult.Failed;
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223) { return FirewallResult.Cancelled; }
        catch (Win32Exception) { return FirewallResult.Failed; }
    }
}
