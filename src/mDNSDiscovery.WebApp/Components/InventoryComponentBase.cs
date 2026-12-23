using mDNSDiscovery.WebApp.Services;
using mDNSDiscovery.WebApp.Services.Inventory;
using Microsoft.AspNetCore.Components;

namespace mDNSDiscovery.WebApp.Components;

/// <summary>A page that shows the network and re-renders after every scan.</summary>
public abstract class InventoryComponentBase : ComponentBase, IDisposable
{
    [Inject]
    protected MdnsDiscoveryService Discovery { get; set; } = default!;

    protected NetworkInventory Inventory { get; private set; } = NetworkInventory.Empty;

    protected override void OnInitialized()
    {
        // Subscribe first, so a scan that finishes in between is not missed.
        Discovery.DevicesChanged += OnDevicesChanged;
        Inventory = Discovery.Inventory;
    }

    /// <summary>Runs on this circuit after <see cref="Inventory"/> has been replaced, before rendering.</summary>
    protected virtual Task OnInventoryChangedAsync() => Task.CompletedTask;

    // Raised on the scan thread, so move to this circuit before touching component state.
    private void OnDevicesChanged() => _ = InvokeAsync(async () =>
    {
        Inventory = Discovery.Inventory;
        StateHasChanged();
        await OnInventoryChangedAsync();
    });

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (disposing)
        {
            Discovery.DevicesChanged -= OnDevicesChanged;
        }
    }
}
