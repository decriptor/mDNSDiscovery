using System.Collections.Concurrent;
using System.Net;
using mDNSDiscovery.WebApp.Services.Inventory;

namespace mDNSDiscovery.WebApp.Services;

/// <summary>
/// Fetches the pictures some devices advertise in their "ic" TXT value. This happens without anyone
/// asking, so it is strict: images only, a size limit, no redirects, and never this machine.
/// </summary>
public sealed class DeviceIconService(IHttpClientFactory httpClientFactory, ILogger<DeviceIconService> logger, TimeProvider clock)
{
    /// <summary>The HTTP client to use, which must not follow redirects.</summary>
    public const string HttpClientName = "DeviceIcon";

    public const int MaxBytes = 256 * 1024;

    private const int ChromecastPort = 8009;
    private static readonly TimeSpan KeepFor = TimeSpan.FromHours(24);
    private static readonly TimeSpan RetryAfter = TimeSpan.FromMinutes(5);

    /// <summary>Keyed by <see cref="InventoryDevice.CacheKey"/>. A null URI is a failure, kept until it is worth retrying.</summary>
    private readonly ConcurrentDictionary<string, (string? DataUri, DateTimeOffset Expires)> _icons = new();

    /// <summary>The icon as a data URI, if it has already been fetched. Never contacts the device.</summary>
    public string? GetCachedIcon(InventoryDevice device)
        => _icons.TryGetValue(device.CacheKey, out var icon) ? icon.DataUri : null;

    /// <summary>Whether the device advertises an icon that has not been tried recently.</summary>
    public bool ShouldFetch(InventoryDevice device)
        => Source(device) is not null
            && !(_icons.TryGetValue(device.CacheKey, out var icon) && icon.Expires > clock.GetUtcNow());

    /// <summary>Fetches the icon from the device. Returns whether there is now one to show.</summary>
    public async Task<bool> FetchAsync(InventoryDevice device)
    {
        if (Source(device) is not { } source)
        {
            return false;
        }

        foreach (var (key, icon) in _icons)
        {
            if (icon.Expires <= clock.GetUtcNow())
            {
                _icons.TryRemove(key, out _);
            }
        }

        // Chromecasts serve it over HTTPS with their own certificate; other devices use HTTP.
        var dataUri = await DownloadAsync(DeviceUrl.For(device.IPAddress, source.Port, source.Path, secure: true))
            ?? await DownloadAsync(DeviceUrl.For(device.IPAddress, source.Port, source.Path));
        _icons[device.CacheKey] = (dataUri, clock.GetUtcNow() + (dataUri is null ? RetryAfter : KeepFor));
        return dataUri is not null;
    }

    private static (int Port, string Path)? Source(InventoryDevice device)
    {
        if (!IPAddress.TryParse(device.IPAddress, out var ip) || IPAddress.IsLoopback(ip))
        {
            return null;
        }

        var service = device.Services.FirstOrDefault(s => !string.IsNullOrEmpty(s.Properties.GetValueOrDefault("ic")));
        return service is null
            ? null
            : (service.Port is > 0 and <= 65535 ? service.Port : ChromecastPort, service.Properties["ic"]);
    }

    private async Task<string?> DownloadAsync(string url)
    {
        try
        {
            using var client = httpClientFactory.CreateClient(HttpClientName);
            client.Timeout = TimeSpan.FromSeconds(1);
            client.MaxResponseContentBufferSize = MaxBytes;

            using var response = await client.GetAsync(url);
            var type = response.Content.Headers.ContentType?.MediaType ?? "image/png";
            var bytes = await response.Content.ReadAsByteArrayAsync();
            if (response.IsSuccessStatusCode && bytes.Length > 0 && type.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
            {
                return $"data:{type};base64,{Convert.ToBase64String(bytes)}";
            }

            logger.LogDebug("No icon at {Url}: {Status}, {Type}, {Length} bytes", url, response.StatusCode, type, bytes.Length);
        }
        catch (Exception ex)
        {
            logger.LogDebug(ex, "Could not fetch an icon from {Url}", url);
        }

        return null;
    }
}
