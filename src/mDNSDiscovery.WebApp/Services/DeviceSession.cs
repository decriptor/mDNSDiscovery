using mDNSDiscovery.WebApp.Services.Inventory;

namespace mDNSDiscovery.WebApp.Services;

/// <summary>
/// What one browser session has asked of devices: tool runs and queries. It outlives the panel, so
/// results are still there after looking at another device or page, and each result belongs to the
/// device it was started for. Registered as scoped, which is one per Blazor circuit.
/// </summary>
public sealed class DeviceSession(
    DeviceQueryService queryService,
    DeviceCacheService cache,
    NetworkDiagnosticsService diagnostics)
{
    private readonly Dictionary<string, List<ToolRun>> _runs = [];
    private readonly HashSet<string> _querying = [];
    private readonly Dictionary<string, string> _queryErrors = [];

    /// <summary>How the panel was left, so it looks the same for the next device and page.</summary>
    public string PanelTab { get; set; } = "overview";
    public bool PanelIsWide { get; set; }

    /// <summary>Raised when a run or query starts or finishes. May arrive on any thread.</summary>
    public event Action? Changed;

    /// <summary>Raised with what finished, for announcing it. Arrives before <see cref="Changed"/>.</summary>
    public event Action<InventoryDevice, string>? Finished;

    /// <summary>The device's tool runs, newest first.</summary>
    public IReadOnlyList<ToolRun> Runs(InventoryDevice device) => _runs.GetValueOrDefault(device.CacheKey) ?? [];

    public bool IsQuerying(InventoryDevice device) => _querying.Contains(device.CacheKey);

    public string? QueryError(InventoryDevice device) => _queryErrors.GetValueOrDefault(device.CacheKey);

    /// <summary>The last query's result, shared by all sessions until it expires.</summary>
    public DeviceExtendedInfo? GetExtendedInfo(InventoryDevice device) => cache.Get(device.CacheKey);

    public Task RunToolAsync(InventoryDevice device, DiagnosticTool tool) => RunToolAsync(device, tool, device.IPAddress);

    public async Task RunToolAsync(InventoryDevice device, DiagnosticTool tool, string target)
    {
        if (!_runs.TryGetValue(device.CacheKey, out var runs))
        {
            _runs[device.CacheKey] = runs = [];
        }

        if (runs.Exists(r => r.IsRunning && r.Tool.Id == tool.Id))
        {
            return;
        }

        var run = new ToolRun(tool, DateTime.UtcNow);
        runs.Insert(0, run);
        Changed?.Invoke();

        try
        {
            run.Result = await tool.Run(diagnostics, target);
        }
        catch (Exception ex)
        {
            run.Result = new DiagnosticResult { Command = tool.Label, Output = $"Could not run: {ex.Message}" };
        }

        Finished?.Invoke(device, tool.Label);
        Changed?.Invoke();
    }

    public async Task QueryAsync(InventoryDevice device)
    {
        if (!_querying.Add(device.CacheKey))
        {
            return;
        }

        _queryErrors.Remove(device.CacheKey);
        Changed?.Invoke();

        try
        {
            cache.Set(device.CacheKey, await queryService.QueryDeviceAsync(device.ToDeviceInfo()));
            Finished?.Invoke(device, "Query");
        }
        catch (Exception ex)
        {
            _queryErrors[device.CacheKey] = ex.Message;
        }
        finally
        {
            _querying.Remove(device.CacheKey);
        }

        Changed?.Invoke();
    }

    /// <summary>The MAC address, which AirPlay devices reveal when queried. Null when unknown.</summary>
    public string? GetMacAddress(InventoryDevice device)
    {
        var parsed = GetExtendedInfo(device)?.AppleInfo?.Endpoints
            .Select(e => e.ParsedData?.GetValueOrDefault("macAddress")?.ToString())
            .FirstOrDefault(m => !string.IsNullOrEmpty(m));
        return parsed ?? device.Services
            .Select(s => s.Properties.GetValueOrDefault("macAddress"))
            .FirstOrDefault(m => !string.IsNullOrEmpty(m));
    }
}
