using System.Net;
using mDNSDiscovery.WebApp.Services.Inventory;

namespace mDNSDiscovery.WebApp.Services;

/// <summary>Links to devices.</summary>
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

    /// <summary>The device's first web service, or its plain address when it advertises none.</summary>
    public static string WebAddress(InventoryDevice device)
    {
        var web = device.Services.FirstOrDefault(s => s.Port > 0 && ServiceNames.ShortType(s.ServiceType) is "http" or "https");
        return web is null
            ? DeviceUrl.For(device.IPAddress)
            : DeviceUrl.For(device.IPAddress, web.Port, secure: ServiceNames.ShortType(web.ServiceType) == "https");
    }
}
