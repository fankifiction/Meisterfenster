using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace Wochenplanung.Presentation.Services;

public static class LanIp
{
    public static IReadOnlyList<string> ListUsableIPv4()
    {
        var found = new List<(string Ip, bool Dhcp)>();
        try
        {
            foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (nic.OperationalStatus != OperationalStatus.Up)
                    continue;
                if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                    continue;
                if (IsVirtualAdapter(nic.Name, nic.Description))
                    continue;

                foreach (var unicast in nic.GetIPProperties().UnicastAddresses)
                {
                    if (unicast.Address.AddressFamily != AddressFamily.InterNetwork)
                        continue;
                    var ip = unicast.Address.ToString();
                    if (!IsUsableIPv4(ip))
                        continue;
                    if (found.Any(x => x.Ip.Equals(ip, StringComparison.OrdinalIgnoreCase)))
                        continue;
                    found.Add((ip, unicast.PrefixOrigin == PrefixOrigin.Dhcp));
                }
            }
        }
        catch
        {
            // ignore
        }

        return PreferOfficeFirst(found);
    }

    public static bool IsUsableIPv4(string ip)
    {
        if (string.IsNullOrWhiteSpace(ip))
            return false;
        if (ip.StartsWith("127.", StringComparison.Ordinal) || ip == IPAddress.Loopback.ToString())
            return false;
        if (ip.StartsWith("169.254.", StringComparison.Ordinal))
            return false;
        if (ip.StartsWith("10.0.2.", StringComparison.Ordinal))
            return false;
        if (ip.StartsWith("192.168.56.", StringComparison.Ordinal))
            return false;
        return true;
    }

    public static bool IsVirtualAdapter(string name, string description)
    {
        var text = $"{name} {description}";
        return Contains(text, "VirtualBox")
            || Contains(text, "VMware")
            || Contains(text, "Docker")
            || Contains(text, "WSL")
            || Contains(text, "Loopback");
    }

    public static IReadOnlyList<string> PreferOfficeFirst(IReadOnlyList<string> ips) =>
        PreferOfficeFirst(ips.Select(ip => (ip, Dhcp: false)));

    public static IReadOnlyList<string> PreferOfficeFirst(IEnumerable<(string Ip, bool Dhcp)> ips)
    {
        return ips
            .OrderByDescending(x => Rank(x.Ip, x.Dhcp))
            .Select(x => x.Ip)
            .ToList();
    }

    public static int Rank(string ip, bool dhcp)
    {
        var score = dhcp ? 100 : 0;
        if (ip.StartsWith("192.168.0.", StringComparison.Ordinal) || ip.StartsWith("192.168.1.", StringComparison.Ordinal))
            score += 50;
        else if (ip.StartsWith("192.168.", StringComparison.Ordinal))
            score += 40;
        else if (ip.StartsWith("10.", StringComparison.Ordinal))
            score += 20;
        else
            score += 10;
        return score;
    }

    private static bool Contains(string haystack, string needle) =>
        haystack.Contains(needle, StringComparison.OrdinalIgnoreCase);
}
