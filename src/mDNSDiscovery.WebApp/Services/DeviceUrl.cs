using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace mDNSDiscovery.WebApp.Services;

/// <summary>
/// Builds and checks URLs from what devices advertise. Anything on the network can advertise anything,
/// so a path must not be able to change the host, and a link must not be able to run a script.
/// </summary>
public static class DeviceUrl
{
    /// <summary>Where cloud hosts serve their credentials.</summary>
    private static readonly IPAddress[] MetadataAddresses =
        [IPAddress.Parse("169.254.169.254"), IPAddress.Parse("fd00:ec2::254")];

    /// <summary>
    /// Whether an advertised address can be another device, and so is safe to contact without being asked.
    /// Rules out this machine under any of its addresses, and addresses that are not a single device.
    /// </summary>
    public static bool IsAnotherDevice(string? ipAddress)
    {
        if (!IPAddress.TryParse(ipAddress, out var ip))
        {
            return false;
        }

        ip = WithoutScope(ip);
        return !IPAddress.IsLoopback(ip)
            && !ip.Equals(IPAddress.IPv6Any)
            && !ip.IsIPv6Multicast
            // 0.x.x.x, then multicast, reserved and broadcast.
            && !(ip.AddressFamily == AddressFamily.InterNetwork && ip.GetAddressBytes()[0] is (0 or >= 224))
            && !MetadataAddresses.Contains(ip)
            && !NetworkInterface.GetAllNetworkInterfaces()
                .SelectMany(n => n.GetIPProperties().UnicastAddresses)
                .Any(a => WithoutScope(a.Address).Equals(ip));
    }

    /// <summary>One form for each address: no IPv4 inside IPv6, and no interface suffix.</summary>
    private static IPAddress WithoutScope(IPAddress ip)
        => ip.IsIPv4MappedToIPv6 ? ip.MapToIPv4() : new IPAddress(ip.GetAddressBytes());

    /// <summary>A URL on the device itself. The path always starts after the host and port.</summary>
    public static string For(string ipAddress, int? port = null, string? path = null, bool secure = false)
    {
        var host = IPAddress.TryParse(ipAddress, out var ip) && ip.AddressFamily == AddressFamily.InterNetworkV6
            ? $"[{ipAddress}]"
            : ipAddress;
        var authority = port > 0 ? $"{host}:{port}" : host;
        var slash = string.IsNullOrEmpty(path) || path.StartsWith('/') ? "" : "/";
        return $"{(secure ? "https" : "http")}://{authority}{slash}{path}";
    }

    /// <summary>Whether an advertised address is safe to show as a link: absolute, and http or https.</summary>
    public static bool IsWebLink(string? url)
        => Uri.TryCreate(url, UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
}
