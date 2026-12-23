using Bunit;
using mDNSDiscovery.Tests.Fakes;
using mDNSDiscovery.WebApp.Components.Devices;
using mDNSDiscovery.WebApp.Services;
using mDNSDiscovery.WebApp.Services.Inventory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.FluentUI.AspNetCore.Components;

namespace mDNSDiscovery.Tests;

[TestClass]
public sealed class DeviceWorkspaceTests
{
    private const string Ip = "192.0.2.20";
    private static readonly NetworkInventory Empty = new InventoryBuilder().Build([], Records.Start);
    private static readonly NetworkInventory WithTv = new InventoryBuilder().Build(
        [Records.Record("TV", Ip, ("_airplay._tcp", 7000, null))], Records.Start);

    private BunitContext _context = null!;

    [TestInitialize]
    public void Setup()
    {
        _context = new BunitContext();
        _context.JSInterop.Mode = JSRuntimeMode.Loose;
        _context.Services.AddLogging().AddHttpClient().AddFluentUIComponents();
        _context.Services.AddSingleton(TimeProvider.System);
        _context.Services.AddSingleton<DeviceIconService>();
        _context.Services.AddSingleton<DeviceCacheService>();
        _context.Services.AddSingleton<NetworkDiagnosticsService>();
        _context.Services.AddSingleton(new DeviceQueryService([], NullLogger<DeviceQueryService>.Instance));
        _context.Services.AddScoped<DeviceSession>();
    }

    [TestCleanup]
    public async Task Cleanup() => await _context.DisposeAsync();

    private IRenderedComponent<DeviceWorkspace> Render(NetworkInventory inventory)
        => _context.Render<DeviceWorkspace>(p => p.Add(w => w.Inventory, inventory));

    /// <summary>The ids of the elements Blazor was told to focus, which only exist while they are rendered.</summary>
    private List<string> Focused(IRenderedComponent<DeviceWorkspace> workspace)
        => [.. _context.JSInterop.Invocations
            .Where(i => i.Identifier == "Blazor._internal.domWrapper.focus")
            .Select(i => ((Microsoft.AspNetCore.Components.ElementReference)i.Arguments[0]!).Id)
            .Select(id => workspace.Markup.Contains(id) ? "present" : "removed")];

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void Opening_FocusesTheHeadingWhetherOrNotTheDeviceIsPresent(bool present)
    {
        var workspace = Render(present ? WithTv : Empty);
        workspace.Render(p => p.Add(w => w.SelectedIp, Ip));

        CollectionAssert.AreEqual(new[] { "present" }, Focused(workspace));
        Assert.AreEqual(present ? "TV" : Ip, workspace.Find("#panel-title").TextContent);
    }

    [TestMethod]
    public void ReopeningADeviceThatLeft_FocusesOnlyWhatIsShown()
    {
        var workspace = Render(WithTv);
        workspace.Render(p => p.Add(w => w.SelectedIp, Ip));
        workspace.Render(p => p.Add(w => w.SelectedIp, null));
        workspace.Render(p => p.Add(w => w.Inventory, Empty));
        workspace.Render(p => p.Add(w => w.SelectedIp, Ip));

        Assert.HasCount(2, Focused(workspace));
        Assert.AreEqual("present", Focused(workspace)[^1]);
        Assert.Contains("Not on the network right now", workspace.Markup);
    }

    [TestMethod]
    public void DeviceAppearingLater_DoesNotTakeFocus()
    {
        var workspace = Render(Empty);
        workspace.Render(p => p.Add(w => w.SelectedIp, Ip));
        workspace.Render(p => p.Add(w => w.Inventory, WithTv));

        Assert.HasCount(1, Focused(workspace));
        Assert.AreEqual("TV", workspace.Find("#panel-title").TextContent);
    }

    [TestMethod]
    public void DeviceLeavingWhileOpen_StaysVisible()
    {
        var workspace = Render(WithTv);
        workspace.Render(p => p.Add(w => w.SelectedIp, Ip));
        workspace.Render(p => p.Add(w => w.Inventory, Empty));

        Assert.AreEqual("TV", workspace.Find("#panel-title").TextContent);
        Assert.Contains("No longer seen", workspace.Markup);
    }

    [TestMethod]
    public async Task FinishedTools_AreAnnouncedInTheOrderTheyFinish()
    {
        var device = WithTv.Devices[0];
        var session = _context.Services.GetRequiredService<DeviceSession>();
        var panel = _context.Render<DevicePanel>(p => p.Add(d => d.Device, device));
        string Announced() => panel.Find("span[role=status]").TextContent;
        static DiagnosticTool Tool(string label, Task<DiagnosticResult> result) => new(label, label, "", (_, _) => result);

        Assert.AreEqual("", Announced());
        var slow = new TaskCompletionSource<DiagnosticResult>();
        var traceroute = session.RunToolAsync(device, Tool("Traceroute", slow.Task));
        await session.RunToolAsync(device, Tool("Port scan", Task.FromResult(new DiagnosticResult())));
        panel.WaitForAssertion(() => Assert.StartsWith("Port scan finished", Announced()));

        slow.SetResult(new DiagnosticResult());
        await traceroute;
        panel.WaitForAssertion(() => Assert.StartsWith("Traceroute finished", Announced()));
    }
}
