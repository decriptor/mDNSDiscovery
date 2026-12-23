using System.Text.RegularExpressions;

namespace mDNSDiscovery.WebApp.Services.Inventory;

/// <summary>
/// Decides what a device is and what to call it from everything on its address. Results depend
/// only on what is advertised, never on the order or freshness of the records.
/// </summary>
public static partial class DeviceClassifier
{
    private static readonly string[] ModelKeys = ["model", "am", "rpMd", "md"];
    private static readonly string[] ComputerModels = ["Mac", "iMac", "iPhone", "iPad"];
    private static readonly string[] MediaModels = ["AppleTV", "AudioAccessory", "HomePod"];

    private static readonly (DeviceCategory Category, string[] Words)[] NameHints =
    [
        (DeviceCategory.Printers, ["printer"]),
        (DeviceCategory.Media, ["tv", "roku", "chromecast", "speaker", "sonos", "echo", "homepod"]),
        (DeviceCategory.Storage, ["nas", "storage", "diskstation"]),
        (DeviceCategory.SmartHome, ["hue", "bridge", "hub", "camera"]),
        (DeviceCategory.ComputersAndPhones, ["macbook", "iphone", "ipad"]),
    ];

    public static DeviceCategory GetCategory(IReadOnlyList<InventoryService> services, IReadOnlyList<string> names)
    {
        // A Mac and an Apple TV can advertise the same services; only the model tells them apart.
        var models = services
            .SelectMany(s => s.Properties)
            .Where(p => ModelKeys.Contains(p.Key, StringComparer.OrdinalIgnoreCase))
            .Select(p => p.Value)
            .ToList();
        var computer = models.Exists(m => StartsWithAny(m, ComputerModels)
            && !m.StartsWith("MacSamba", StringComparison.OrdinalIgnoreCase)); // Samba's default model string
        var media = models.Exists(m => StartsWithAny(m, MediaModels));
        if (computer != media)
        {
            return computer ? DeviceCategory.ComputersAndPhones : DeviceCategory.Media;
        }

        var types = services.Select(s => ServiceNames.ShortType(s.ServiceType)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        bool Has(params ReadOnlySpan<string> any)
        {
            foreach (var type in any)
            {
                if (types.Contains(type))
                {
                    return true;
                }
            }

            return false;
        }

        if (Has("ipp", "printer"))
        {
            return DeviceCategory.Printers;
        }

        if (Has("googlecast", "sonos", "spotify-connect", "roku-rcp", "ecp"))
        {
            return DeviceCategory.Media;
        }

        if (Has("ssh", "sftp-ssh") && Has("airplay", "raop", "companion-link"))
        {
            return DeviceCategory.ComputersAndPhones;
        }

        if (Has("airplay", "raop"))
        {
            return DeviceCategory.Media;
        }

        if (Has("homekit", "hap", "hue", "matter", "matterc"))
        {
            return DeviceCategory.SmartHome;
        }

        if (Has("smb") && !Has("companion-link"))
        {
            return DeviceCategory.Storage;
        }

        if (Has("companion-link", "ssh", "sftp-ssh"))
        {
            return DeviceCategory.ComputersAndPhones;
        }

        return FromNames(names);
    }

    public static string GetName(
        string ipAddress,
        IReadOnlyList<InventoryService> services,
        IReadOnlyList<string> names,
        string vendor,
        string deviceType)
    {
        var castName = services
            .Where(s => ServiceNames.ShortType(s.ServiceType).Equals("googlecast", StringComparison.OrdinalIgnoreCase))
            .Select(s => s.Properties.GetValueOrDefault("fn"))
            .Where(n => !string.IsNullOrWhiteSpace(n))
            .Order(StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault();
        if (castName is not null)
        {
            return castName;
        }

        var readable = names
            .Select(n => ServicePrefix().Replace(n, "").Trim())
            .Where(n => n.Length > 0 && n != ipAddress && !IsId(n))
            .Order(StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault();
        if (readable is not null)
        {
            return readable;
        }

        var kind = names.Any(n => n.StartsWith("RINCON_", StringComparison.OrdinalIgnoreCase)) ? "Sonos speaker"
            : deviceType == UnknownType && vendor.Length > 0 ? $"{vendor} device"
            : deviceType;
        var lastPart = ipAddress[(ipAddress.LastIndexOfAny(['.', ':']) + 1)..];
        return $"{kind} .{lastPart}";
    }

    public static string GetVendor(IReadOnlyList<InventoryService> services, IReadOnlyList<string> names)
        => DeviceIconHelper.GetDeviceVendor(Combine(services, names));

    public static string GetDeviceType(IReadOnlyList<InventoryService> services, IReadOnlyList<string> names)
        => DeviceIconHelper.GetDeviceType(Combine(services, names));

    private const string UnknownType = "Network Device";

    /// <summary>The helpers look for fragments, so one record holding every type and name considers them all.</summary>
    private static DeviceInfo Combine(IReadOnlyList<InventoryService> services, IReadOnlyList<string> names)
    {
        var properties = new Dictionary<string, string>();
        foreach (var (key, value) in services.SelectMany(s => s.Properties))
        {
            properties.TryAdd(key, value);
        }

        return new DeviceInfo
        {
            Name = string.Join(' ', names),
            ServiceType = string.Join(' ', services.Select(s => s.ServiceType)),
            Properties = properties,
        };
    }

    private static DeviceCategory FromNames(IReadOnlyList<string> names)
    {
        var words = names.SelectMany(n => NonWord().Split(n)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var (category, hints) in NameHints)
        {
            if (words.Overlaps(hints))
            {
                return category;
            }
        }

        return DeviceCategory.Other;
    }

    private static bool StartsWithAny(string value, string[] prefixes)
        => prefixes.Any(p => value.StartsWith(p, StringComparison.OrdinalIgnoreCase));

    private static bool IsId(string name)
        => name.StartsWith("RINCON_", StringComparison.OrdinalIgnoreCase) || Guid.TryParse(name, out _) || HexRun().IsMatch(name);

    // AirPlay audio puts the hardware address in front ("001122334455@Name"), and a sleep proxy
    // its rank ("70-35-60-63.1 Name").
    [GeneratedRegex(@"^(?:[0-9A-Fa-f]+@|\d+-\d+-\d+-\d+(?:\.\d+)? )")]
    private static partial Regex ServicePrefix();

    [GeneratedRegex("[0-9A-Fa-f]{12,}")]
    private static partial Regex HexRun();

    [GeneratedRegex(@"[\W_]+")]
    private static partial Regex NonWord();
}
