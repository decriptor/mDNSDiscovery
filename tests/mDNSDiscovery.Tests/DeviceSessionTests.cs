using mDNSDiscovery.Tests.Fakes;
using mDNSDiscovery.WebApp.Services;
using mDNSDiscovery.WebApp.Services.Inventory;
using Microsoft.Extensions.Logging.Abstractions;

namespace mDNSDiscovery.Tests;

[TestClass]
public sealed class DeviceSessionTests
{
    private readonly FakeQueryService _query = new();
    private readonly DeviceSession _session;
    private readonly InventoryDevice _tv;
    private readonly InventoryDevice _printer;

    public DeviceSessionTests()
    {
        _session = new DeviceSession(
            _query,
            new DeviceCacheService(NullLogger<DeviceCacheService>.Instance),
            new NetworkDiagnosticsService(NullLogger<NetworkDiagnosticsService>.Instance));
        var inventory = new InventoryBuilder().Build(
        [
            Records.Record("TV", "192.0.2.1", ("_airplay._tcp", 7000, null), ("_googlecast._tcp", 8009, null)),
            Records.Record("Printer", "192.0.2.2", ("_ipp._tcp", 631, null)),
        ], Records.Start);
        _tv = inventory.Find("192.0.2.1")!;
        _printer = inventory.Find("192.0.2.2")!;
    }

    private static DiagnosticTool Tool(string label, Task<DiagnosticResult> result)
        => new(label.ToLowerInvariant(), label, "", (_, _) => result);

    private static DiagnosticResult Result(string output) => new() { Command = "example", Output = output };

    [TestMethod]
    public async Task ToolResult_StaysWithTheDeviceItWasStartedFor()
    {
        var slow = new TaskCompletionSource<DiagnosticResult>();
        var running = _session.RunToolAsync(_tv, Tool("Ping", slow.Task));
        await _session.RunToolAsync(_printer, Tool("Ping", Task.FromResult(Result("printer"))));

        slow.SetResult(Result("tv"));
        await running;

        Assert.AreEqual("tv", _session.Runs(_tv).Single().Result!.Output);
        Assert.AreEqual("printer", _session.Runs(_printer).Single().Result!.Output);
    }

    [TestMethod]
    public async Task Runs_AreNewestFirstAndVisibleWhileRunning()
    {
        await _session.RunToolAsync(_tv, Tool("First", Task.FromResult(Result("1"))));
        var pending = new TaskCompletionSource<DiagnosticResult>();
        var changes = 0;
        _session.Changed += () => changes++;
        var running = _session.RunToolAsync(_tv, Tool("Second", pending.Task));

        CollectionAssert.AreEqual(new[] { "Second", "First" }, _session.Runs(_tv).Select(r => r.Tool.Label).ToList());
        Assert.IsTrue(_session.Runs(_tv)[0].IsRunning);
        Assert.AreEqual(1, changes);

        pending.SetResult(Result("2"));
        await running;
        Assert.IsFalse(_session.Runs(_tv)[0].IsRunning);
        Assert.AreEqual(2, changes);
    }

    [TestMethod]
    public async Task FailingTool_RecordsTheError()
    {
        await _session.RunToolAsync(_tv, Tool("Ping", Task.FromException<DiagnosticResult>(new InvalidOperationException("no route"))));

        var run = _session.Runs(_tv).Single();
        Assert.IsFalse(run.IsRunning);
        Assert.Contains("no route", run.Result!.Output);
    }

    [TestMethod]
    public async Task SameToolTwiceAtOnce_RunsOnce()
    {
        var pending = new TaskCompletionSource<DiagnosticResult>();
        var tool = Tool("Ping", pending.Task);
        var first = _session.RunToolAsync(_tv, tool);
        await _session.RunToolAsync(_tv, tool);

        Assert.HasCount(1, _session.Runs(_tv));
        pending.SetResult(Result("done"));
        await first;
    }

    [TestMethod]
    public async Task Query_SendsEveryEndpointAndStoresTheResultForThatDevice()
    {
        var running = _session.QueryAsync(_tv);
        await _session.QueryAsync(_tv);

        Assert.IsTrue(_session.IsQuerying(_tv));
        Assert.IsFalse(_session.IsQuerying(_printer));
        Assert.HasCount(1, _query.Received);
        CollectionAssert.AreEquivalent(new[] { 7000, 8009 }, _query.Received[0].Endpoints.Select(e => e.Port).ToList());

        _query.Finish();
        await running;

        Assert.IsFalse(_session.IsQuerying(_tv));
        Assert.IsNotNull(_session.GetExtendedInfo(_tv));
        Assert.IsNull(_session.GetExtendedInfo(_printer));
    }

    [TestMethod]
    public async Task FailingQuery_ReportsAndCanBeRetried()
    {
        var running = _session.QueryAsync(_tv);
        _query.Fail(new InvalidOperationException("no answer"));
        await running;

        Assert.IsFalse(_session.IsQuerying(_tv));
        Assert.AreEqual("no answer", _session.QueryError(_tv));

        running = _session.QueryAsync(_tv);
        Assert.IsNull(_session.QueryError(_tv));
        _query.Finish();
        await running;
        Assert.IsNotNull(_session.GetExtendedInfo(_tv));
    }

    private sealed class FakeQueryService() : DeviceQueryService([], NullLogger<DeviceQueryService>.Instance)
    {
        private TaskCompletionSource<DeviceExtendedInfo> _pending = new();

        public List<DeviceInfo> Received { get; } = [];

        public override Task<DeviceExtendedInfo> QueryDeviceAsync(DeviceInfo device)
        {
            Received.Add(device);
            _pending = new();
            return _pending.Task;
        }

        public void Finish() => _pending.SetResult(new DeviceExtendedInfo { Device = Received[^1] });

        public void Fail(Exception error) => _pending.SetException(error);
    }
}
