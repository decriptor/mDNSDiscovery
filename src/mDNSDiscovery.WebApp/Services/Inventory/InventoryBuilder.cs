using System.Collections.ObjectModel;

namespace mDNSDiscovery.WebApp.Services.Inventory;

/// <summary>
/// Turns the scanner's mutable records into a <see cref="NetworkInventory"/> after each scan, and
/// remembers when each address first appeared. Not thread safe: the scan loop owns it.
/// </summary>
public sealed class InventoryBuilder
{
    public static readonly TimeSpan NewFor = TimeSpan.FromMinutes(5);
    public static readonly TimeSpan QuietAfter = TimeSpan.FromSeconds(90);

    /// <summary>With no scan for this long, scanning has broken down or this machine was asleep.</summary>
    public static readonly TimeSpan StalledAfter = TimeSpan.FromMinutes(2);

    /// <summary>One scan often misses devices, so arrivals only count once the first few are done.</summary>
    private const int SettlingScans = 3;

    private Dictionary<string, (DateTime FirstSeen, bool Arrived)> _tracked = [];
    private int _scanCount;
    private int _settling;
    private DateTime _previousScan;

    public NetworkInventory Build(IEnumerable<DeviceInfo> records, DateTime scannedAt)
    {
        _scanCount++;
        if (scannedAt - _previousScan > StalledAfter)
        {
            _settling = SettlingScans;
        }

        _previousScan = scannedAt;
        var isSettling = _settling > 0;
        _settling = Math.Max(0, _settling - 1);
        var tracked = new Dictionary<string, (DateTime FirstSeen, bool Arrived)>();
        var devices = new List<InventoryDevice>();

        // Anything on the network can answer a scan, and Zeroconf passes on what was missing from the
        // answer as null. Without an address there is nothing to show or select.
        foreach (var group in records.Where(r => !string.IsNullOrEmpty(r.IPAddress)).GroupBy(r => r.IPAddress))
        {
            if (!_tracked.TryGetValue(group.Key, out var seen))
            {
                seen = (scannedAt, Arrived: !isSettling);
            }

            tracked[group.Key] = seen;
            devices.Add(BuildDevice(group.Key, [.. group], seen.FirstSeen, seen.Arrived, scannedAt));
        }

        _tracked = tracked;
        return new NetworkInventory(
            [
                .. devices
                    .OrderBy(d => d.Category)
                    .ThenBy(d => d.Name, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(d => d.IPAddress, StringComparer.Ordinal),
            ],
            scannedAt,
            _scanCount);
    }

    private static InventoryDevice BuildDevice(
        string ipAddress, List<DeviceInfo> records, DateTime firstSeen, bool arrived, DateTime scannedAt)
    {
        List<InventoryService> services =
        [
            .. records
                .SelectMany(r => r.Endpoints, (r, e) => new InventoryService(
                    r.Name ?? "",
                    e.ServiceType,
                    ServiceNames.Friendly(e.ServiceType),
                    e.Port,
                    new ReadOnlyDictionary<string, string>(e.Properties.ToDictionary(p => p.Key, p => p.Value ?? "")),
                    e.LastSeen))
                .OrderBy(s => s.FriendlyName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(s => s.Port)
                .ThenBy(s => s.RecordName, StringComparer.Ordinal),
        ];
        List<string> names = [.. records.Select(r => r.Name ?? "").Distinct().Order(StringComparer.Ordinal)];
        var lastSeen = records.Max(r => r.LastSeen);
        var vendor = DeviceClassifier.GetVendor(services, names);
        var deviceType = DeviceClassifier.GetDeviceType(services, names);
        var name = DeviceClassifier.GetName(ipAddress, services, names, vendor, deviceType);

        string[] searchable =
        [
            name, ipAddress, vendor, deviceType, .. names,
            .. services.SelectMany(s => (string[])[s.ServiceType, s.FriendlyName, .. s.Properties.Keys, .. s.Properties.Values]),
        ];

        return new InventoryDevice(
            ipAddress,
            name,
            DeviceClassifier.GetCategory(services, names),
            vendor,
            deviceType,
            names,
            services,
            firstSeen,
            lastSeen,
            IsNew: arrived && scannedAt - firstSeen < NewFor,
            IsQuiet: scannedAt - lastSeen >= QuietAfter,
            string.Join('\n', searchable.Where(s => !string.IsNullOrWhiteSpace(s)).Distinct()).ToLowerInvariant());
    }
}
