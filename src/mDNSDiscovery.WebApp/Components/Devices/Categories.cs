using System.Text.RegularExpressions;
using mDNSDiscovery.WebApp.Services.Inventory;
using Microsoft.FluentUI.AspNetCore.Components;
using Icons = Microsoft.FluentUI.AspNetCore.Components.Icons;

namespace mDNSDiscovery.WebApp.Components.Devices;

/// <summary>How each <see cref="DeviceCategory"/> is shown. The hues are in app.css, by <see cref="CssName"/>.</summary>
public static partial class Categories
{
    public static string Label(this DeviceCategory category) => category switch
    {
        DeviceCategory.SmartHome => "Smart home",
        DeviceCategory.ComputersAndPhones => "Computers & phones",
        _ => category.ToString(),
    };

    public static string CssName(this DeviceCategory category) => category switch
    {
        DeviceCategory.Media => "media",
        DeviceCategory.Printers => "printers",
        DeviceCategory.Storage => "storage",
        DeviceCategory.SmartHome => "smart-home",
        DeviceCategory.ComputersAndPhones => "computers",
        _ => "other",
    };

    /// <summary>The category's icon, or a closer one where speakers and phones are easy to tell.</summary>
    public static Icon Icon(this InventoryDevice device) => device.Category switch
    {
        DeviceCategory.Media when Mentions(device, "speaker", "home mini", "nest mini", "nest audio", "homepod")
            || (!Mentions(device, "tv", "chromecast", "roku")
                && device.Services.Any(s => ServiceNames.ShortType(s.ServiceType) is "raop" or "sonos" or "spotify-connect"))
            => new Icons.Regular.Size24.Speaker2(),
        DeviceCategory.ComputersAndPhones when Mentions(device, "iphone", "ipad", "phone", "tablet")
            => new Icons.Regular.Size24.PhoneTablet(),
        _ => device.Category.Icon(),
    };

    /// <summary>The icon's outline as SVG path data, on a 24 by 24 grid, for drawing on a canvas.</summary>
    public static string IconPath(this InventoryDevice device)
        => string.Concat(PathData().Matches(device.Icon().Content).Select(m => m.Groups[1].Value));

    [GeneratedRegex("\\bd=[\"']([^\"']+)[\"']")]
    private static partial Regex PathData();

    private static bool Mentions(InventoryDevice device, params ReadOnlySpan<string> words)
    {
        foreach (var word in words)
        {
            if (device.Name.Contains(word, StringComparison.OrdinalIgnoreCase)
                || device.Services.Any(s => s.Properties.Any(p => p.Key is "model" or "am" or "rpMd" or "md"
                    && p.Value.Contains(word, StringComparison.OrdinalIgnoreCase))))
            {
                return true;
            }
        }

        return false;
    }

    private static Icon Icon(this DeviceCategory category) => category switch
    {
        DeviceCategory.Media => new Icons.Regular.Size24.Tv(),
        DeviceCategory.Printers => new Icons.Regular.Size24.Print(),
        DeviceCategory.Storage => new Icons.Regular.Size24.Storage(),
        DeviceCategory.SmartHome => new Icons.Regular.Size24.Lightbulb(),
        DeviceCategory.ComputersAndPhones => new Icons.Regular.Size24.Laptop(),
        _ => new Icons.Regular.Size24.Router(),
    };
}
