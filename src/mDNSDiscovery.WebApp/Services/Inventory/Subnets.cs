using System.Net;
using System.Net.Sockets;

namespace mDNSDiscovery.WebApp.Services.Inventory;

/// <summary>Devices grouped the way the map shows them.</summary>
public sealed record Subnet(string Name, IReadOnlyList<InventoryDevice> Devices)
{
    public int ServiceCount => Devices.Sum(d => d.Services.Count);

    /// <summary>An IPv4 address's /24, which is a guess: scans do not report the real prefix. IPv6 is one group.</summary>
    public static string NameFor(string ipAddress)
        => IPAddress.TryParse(ipAddress, out var ip) && ip.AddressFamily == AddressFamily.InterNetwork
            ? $"{ipAddress[..ipAddress.LastIndexOf('.')]}.0/24"
            : "IPv6";

    /// <summary>Largest first, with each one's devices in address order.</summary>
    public static IReadOnlyList<Subnet> Group(IEnumerable<InventoryDevice> devices)
        => [.. devices
            .GroupBy(d => NameFor(d.IPAddress))
            .Select(g => new Subnet(g.Key, [.. g.OrderBy(d => d.IPAddress, IPAddressComparer.Instance)]))
            .OrderByDescending(s => s.Devices.Count)
            .ThenBy(s => s.Name, StringComparer.Ordinal)];
}
