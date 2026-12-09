using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace PadDeck.Core;

public static class NetInfo
{
    /// <summary>IPv4 addresses a tablet on the same network could reach, likeliest first.</summary>
    public static List<string> LocalAddresses()
    {
        var found = new List<(string Ip, bool HasGateway)>();
        try
        {
            foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (nic.OperationalStatus != OperationalStatus.Up) continue;
                if (nic.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel) continue;
                var props = nic.GetIPProperties();
                var gateway = props.GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork);
                foreach (var a in props.UnicastAddresses)
                {
                    if (a.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                    var ip = a.Address.ToString();
                    if (ip.StartsWith("169.254.") || ip.StartsWith("127.")) continue;
                    found.Add((ip, gateway));
                }
            }
        }
        catch (NetworkInformationException) { }
        return found.OrderByDescending(f => f.HasGateway).Select(f => f.Ip).Distinct().ToList();
    }

    /// <summary>
    /// "pcname.local": the name Windows answers to on the home network, which stays the same when the
    /// router hands out a new IP address. Null when the PC name would not survive in a web address.
    /// </summary>
    public static string? LocalName(string? machineName = null)
    {
        var name = (machineName ?? Environment.MachineName).Trim().ToLowerInvariant();
        if (name.Length == 0 || name.Length > 63 || name.StartsWith('-') || name.EndsWith('-')) return null;
        foreach (var c in name)
            if (!(c is >= 'a' and <= 'z' or >= '0' and <= '9' or '-')) return null;
        return name + ".local";
    }
}
