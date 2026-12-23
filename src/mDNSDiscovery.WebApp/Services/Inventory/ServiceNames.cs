namespace mDNSDiscovery.WebApp.Services.Inventory;

/// <summary>Plain names for mDNS service types.</summary>
public static class ServiceNames
{
    private static readonly Dictionary<string, string> Known = new(StringComparer.OrdinalIgnoreCase)
    {
        ["http"] = "Web",
        ["https"] = "Secure web",
        ["printer"] = "Printer (LPD)",
        ["ipp"] = "Printing",
        ["airplay"] = "AirPlay",
        ["googlecast"] = "Chromecast",
        ["homekit"] = "HomeKit",
        ["hap"] = "HomeKit accessory",
        ["ssh"] = "SSH",
        ["sftp-ssh"] = "SFTP",
        ["smb"] = "File sharing",
        ["device-info"] = "Device info",
        ["raop"] = "AirPlay audio",
        ["sleep-proxy"] = "Sleep proxy",
        ["sonos"] = "Sonos",
        ["spotify-connect"] = "Spotify Connect",
        ["roku-rcp"] = "Roku remote",
        ["ecp"] = "Roku control",
        ["hue"] = "Philips Hue",
        ["companion-link"] = "Apple Companion",
        ["airpointer"] = "AirPlay pointer",
        ["matter"] = "Matter",
        ["matterc"] = "Matter setup",
    };

    public static bool IsKnown(string serviceType) => Known.ContainsKey(ShortType(serviceType));

    public static string Friendly(string serviceType)
    {
        var shortType = ShortType(serviceType);
        return Known.GetValueOrDefault(shortType, shortType);
    }

    /// <summary>"_ipp._tcp.local." becomes "ipp".</summary>
    public static string ShortType(string serviceType)
    {
        var type = serviceType.Trim('.');
        foreach (var suffix in (ReadOnlySpan<string>)["._tcp.local", "._udp.local"])
        {
            if (type.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
            {
                type = type[..^suffix.Length];
                break;
            }
        }

        return type.TrimStart('_');
    }
}
