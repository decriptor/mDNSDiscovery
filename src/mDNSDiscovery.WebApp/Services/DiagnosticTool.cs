namespace mDNSDiscovery.WebApp.Services;

/// <summary>A network check that can be run against a device from its panel.</summary>
/// <param name="Run">Runs the check against a target: an IP address, or a MAC address for Wake-on-LAN.</param>
public sealed record DiagnosticTool(
    string Id,
    string Label,
    string Description,
    Func<NetworkDiagnosticsService, string, Task<DiagnosticResult>> Run)
{
    private const int HttpsPort = 443;

    /// <summary>The ports a port scan tries, from the panel and from the API.</summary>
    public static IReadOnlyList<int> CommonPorts { get; } =
        [21, 22, 23, 25, 53, 80, 110, 143, 443, 445, 548, 631, 3389, 5000, 5353, 8008, 8080, 8443, 9000];

    public static DiagnosticTool Ping { get; } = new(
        "ping", "Ping", "Check that it answers, and how fast", (service, ip) => service.PingAsync(ip));

    /// <summary>The tools that need only an IP address.</summary>
    public static IReadOnlyList<DiagnosticTool> All { get; } =
    [
        Ping,
        new("portscan", "Port scan", $"Try {CommonPorts.Count} common ports", (service, ip) => service.PortScanAsync(ip, [.. CommonPorts])),
        new("traceroute", "Traceroute", "Show the path to it", (service, ip) => service.TracerouteAsync(ip)),
        new("nslookup", "DNS lookup", "Find the name for its address", (service, ip) => service.NslookupAsync(ip)),
        new("sslcert", "Certificate", "Inspect its HTTPS certificate", (service, ip) => service.SslCertificateAsync(ip, HttpsPort)),
        new("bandwidth", "Latency", "Measure latency and packet loss", (service, ip) => service.BandwidthTestAsync(ip)),
    ];

    public static DiagnosticTool WakeOnLan { get; } = new(
        "wakeonlan", "Wake-on-LAN", "Send a wake-up packet", (service, mac) => service.WakeOnLanAsync(mac));
}

/// <summary>One use of a tool. <see cref="Result"/> is null until it finishes.</summary>
public sealed class ToolRun(DiagnosticTool tool, DateTime startedAt)
{
    public DiagnosticTool Tool { get; } = tool;
    public DateTime StartedAt { get; } = startedAt;
    public DiagnosticResult? Result { get; internal set; }
    public bool IsRunning => Result is null;
}
