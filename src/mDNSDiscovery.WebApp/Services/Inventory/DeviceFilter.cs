using System.Net;

namespace mDNSDiscovery.WebApp.Services.Inventory;

public enum DeviceSort
{
    Name,
    NameDescending,
    IPAddress,
    LastSeen,
    LastSeenOldest,
    Vendor,
    Type,
}

/// <summary>What the device list is narrowed to, and the order within each category.</summary>
public sealed record DeviceFilter
{
    public DeviceCategory? Category { get; init; }
    public string Search { get; init; } = "";
    public string Vendor { get; init; } = "";
    public string DeviceType { get; init; } = "";
    public DeviceSort Sort { get; init; }

    public bool IsDefault => this == new DeviceFilter();

    /// <summary>The matching devices, grouped by category in display order.</summary>
    public IReadOnlyList<IGrouping<DeviceCategory, InventoryDevice>> Apply(IEnumerable<InventoryDevice> devices)
    {
        var search = Search.Trim().ToLowerInvariant();
        var matching = devices.Where(d =>
            (Category is null || d.Category == Category)
            && (Vendor.Length == 0 || d.Vendor == Vendor)
            && (DeviceType.Length == 0 || d.DeviceType == DeviceType)
            && d.SearchText.Contains(search, StringComparison.Ordinal));

        var byName = StringComparer.OrdinalIgnoreCase;
        var sorted = Sort switch
        {
            DeviceSort.NameDescending => matching.OrderByDescending(d => d.Name, byName),
            DeviceSort.IPAddress => matching.OrderBy(d => d.IPAddress, IPAddressComparer.Instance),
            DeviceSort.LastSeen => matching.OrderByDescending(d => d.LastSeen).ThenBy(d => d.Name, byName),
            DeviceSort.LastSeenOldest => matching.OrderBy(d => d.LastSeen).ThenBy(d => d.Name, byName),
            DeviceSort.Vendor => matching.OrderBy(d => d.Vendor, byName).ThenBy(d => d.Name, byName),
            DeviceSort.Type => matching.OrderBy(d => d.DeviceType, byName).ThenBy(d => d.Name, byName),
            _ => matching.OrderBy(d => d.Name, byName),
        };

        return [.. sorted.GroupBy(d => d.Category).OrderBy(g => g.Key)];
    }
}

/// <summary>Orders addresses by value, so .9 comes before .10, with IPv4 before IPv6.</summary>
public sealed class IPAddressComparer : IComparer<string>
{
    public static IPAddressComparer Instance { get; } = new();

    public int Compare(string? x, string? y)
    {
        var left = Bytes(x);
        var right = Bytes(y);
        return left.Length != right.Length
            ? left.Length.CompareTo(right.Length)
            : left.AsSpan().SequenceCompareTo(right);
    }

    private static byte[] Bytes(string? address)
        => IPAddress.TryParse(address, out var parsed) ? parsed.GetAddressBytes() : [];
}
