namespace mDNSDiscovery.Tests.Fakes;

/// <summary>Builds discovery records the way the scanner does, with a chosen last-seen time.</summary>
public static class Records
{
    public static readonly DateTime Start = new(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);

    public static DeviceInfo Record(string name, string ip, params (string Type, int Port, Dictionary<string, string>? Txt)[] services)
        => RecordAt(Start, name, ip, services);

    public static DeviceInfo RecordAt(
        DateTime lastSeen,
        string name,
        string ip,
        params (string Type, int Port, Dictionary<string, string>? Txt)[] services)
    {
        var endpoints = services
            .Select(s => new ServiceEndpoint
            {
                ServiceType = $"{s.Type}.local.",
                Port = s.Port,
                Properties = s.Txt ?? [],
                LastSeen = lastSeen,
            })
            .ToList();

        return new DeviceInfo
        {
            Name = name,
            IPAddress = ip,
            LastSeen = lastSeen,
            ServiceType = endpoints.FirstOrDefault()?.ServiceType ?? "",
            Port = endpoints.FirstOrDefault()?.Port ?? 0,
            Properties = endpoints.FirstOrDefault()?.Properties ?? [],
            Endpoints = endpoints,
        };
    }
}
