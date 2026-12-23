using System.Net;

namespace mDNSDiscovery.WebApp.Services;

/// <summary>Reads the links the web app used before devices were selected with <c>?device=</c>.</summary>
public static class DeviceSelection
{
    /// <summary>Old links were "name_address". Names can contain underscores; addresses cannot.</summary>
    public static bool TryParseLegacyId(string? id, out string ipAddress)
    {
        var candidate = id?[(id.LastIndexOf('_') + 1)..] ?? "";
        var valid = id?.Contains('_') == true && IPAddress.TryParse(candidate, out _);
        ipAddress = valid ? candidate : "";
        return valid;
    }
}
