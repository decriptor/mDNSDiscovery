using System.Net;
using System.Net.Sockets;

namespace mDNSDiscovery.WebApp.Services;

/// <summary>
/// Builds and checks URLs from what devices advertise. Anything on the network can advertise anything,
/// so a path must not be able to change the host, and a link must not be able to run a script.
/// </summary>
public static class DeviceUrl
{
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
