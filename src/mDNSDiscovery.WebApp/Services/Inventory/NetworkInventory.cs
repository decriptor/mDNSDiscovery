namespace mDNSDiscovery.WebApp.Services.Inventory;

/// <summary>What kind of thing a device is. The order is the display order.</summary>
public enum DeviceCategory
{
    Media,
    Printers,
    Storage,
    SmartHome,
    ComputersAndPhones,
    Other,
}

/// <summary>One advertised endpoint, with the name of the record it came from.</summary>
public sealed record InventoryService(
    string RecordName,
    string ServiceType,
    string FriendlyName,
    int Port,
    IReadOnlyDictionary<string, string> Properties,
    DateTime LastSeen);

/// <summary>Everything advertised from one IP address, as of one scan.</summary>
public sealed record InventoryDevice(
    string IPAddress,
    string Name,
    DeviceCategory Category,
    string Vendor,
    string DeviceType,
    IReadOnlyList<string> RawNames,
    IReadOnlyList<InventoryService> Services,
    DateTime FirstSeen,
    DateTime LastSeen,
    bool IsNew,
    bool IsQuiet,
    string SearchText)
{
    /// <summary>
    /// Identifies this stay on the network. An address that leaves and returns gets a new key, so
    /// results gathered from whatever held it before are never shown for it.
    /// </summary>
    public string CacheKey { get; } = $"{IPAddress}|{FirstSeen.Ticks}";

    /// <summary>Service names without repeats, for one-line summaries.</summary>
    public IReadOnlyList<string> ServiceNames { get; } = [.. Services.Select(s => s.FriendlyName).Distinct()];

    /// <summary>A fresh, mutable copy for the parsers, holding every endpoint on the address.</summary>
    public DeviceInfo ToDeviceInfo()
    {
        var primary = Services.FirstOrDefault(s => s.Port > 0) ?? Services.FirstOrDefault();
        return new DeviceInfo
        {
            Name = Name,
            IPAddress = IPAddress,
            LastSeen = LastSeen,
            ServiceType = primary?.ServiceType ?? "",
            Port = primary?.Port ?? 0,
            Properties = primary is null ? [] : new(primary.Properties),
            Endpoints =
            [
                .. Services.Select(s => new ServiceEndpoint
                {
                    ServiceType = s.ServiceType,
                    Port = s.Port,
                    Properties = new(s.Properties),
                    LastSeen = s.LastSeen,
                }),
            ],
        };
    }
}

/// <summary>An immutable picture of the network after one scan. Safe to share between threads.</summary>
public sealed record NetworkInventory(IReadOnlyList<InventoryDevice> Devices, DateTime ScannedAt, int ScanCount)
{
    public static NetworkInventory Empty { get; } = new([], DateTime.MinValue, 0);

    public int ServiceCount { get; } = Devices.Sum(d => d.Services.Count);

    public InventoryDevice? Find(string? ipAddress)
        => ipAddress is null ? null : Devices.FirstOrDefault(d => d.IPAddress == ipAddress);
}
