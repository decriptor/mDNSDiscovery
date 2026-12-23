using mDNSDiscovery.Tests.Fakes;
using mDNSDiscovery.WebApp.Services.Inventory;

namespace mDNSDiscovery.Tests.Inventory;

[TestClass]
public sealed class InventoryBuilderTests
{
    private const string Ip = "192.0.2.20";
    private static readonly DateTime Start = Records.Start;

    private static DeviceInfo Printer(DateTime seen) => Records.RecordAt(seen, "Printer", Ip, ("_ipp._tcp", 631, null));
    private static DeviceInfo Speaker(DateTime seen) => Records.RecordAt(seen, "Speaker", "192.0.2.21", ("_airplay._tcp", 7000, null));

    /// <summary>Runs three scans, so startup is over, and returns the time of the third.</summary>
    private static DateTime FinishStartup(InventoryBuilder builder)
    {
        for (var i = 0; i < 3; i++)
        {
            builder.Build([Speaker(Start.AddSeconds(32 * i))], Start.AddSeconds(32 * i));
        }

        return Start.AddSeconds(64);
    }

    [TestMethod]
    public void DevicesFoundInTheFirstThreeScans_AreNotNew()
    {
        var builder = new InventoryBuilder();
        builder.Build([], Start);
        builder.Build([], Start.AddSeconds(32));

        var third = Start.AddSeconds(64);
        Assert.IsFalse(builder.Build([Printer(third)], third).Devices.Single().IsNew);
    }

    [TestMethod]
    public void LaterArrival_IsNewForFiveMinutes()
    {
        var builder = new InventoryBuilder();
        var arrived = FinishStartup(builder).AddSeconds(32);

        Assert.IsTrue(builder.Build([Printer(arrived)], arrived).Find(Ip)!.IsNew);

        var almost = arrived.AddMinutes(5).AddSeconds(-1);
        Assert.IsTrue(builder.Build([Printer(almost)], almost).Find(Ip)!.IsNew);

        var over = arrived.AddMinutes(5);
        Assert.IsFalse(builder.Build([Printer(over)], over).Find(Ip)!.IsNew);
    }

    [TestMethod]
    [DataRow(89, false)]
    [DataRow(90, true)]
    public void Quiet_StartsAtNinetySeconds(int silentSeconds, bool expected)
    {
        var device = new InventoryBuilder().Build([Printer(Start)], Start.AddSeconds(silentSeconds)).Devices.Single();
        Assert.AreEqual(expected, device.IsQuiet);
    }

    [TestMethod]
    public void Quiet_UsesTheMostRecentRecordOnTheAddress()
    {
        var now = Start.AddMinutes(3);
        var device = new InventoryBuilder()
            .Build([Printer(Start), Records.RecordAt(now, "Printer web", Ip, ("_http._tcp", 80, null))], now)
            .Devices.Single();

        Assert.IsFalse(device.IsQuiet);
        Assert.AreEqual(now, device.LastSeen);
    }

    [TestMethod]
    public void ReturningAddress_IsNewAgainWithANewCacheKey()
    {
        var builder = new InventoryBuilder();
        var first = FinishStartup(builder).AddSeconds(32);
        var before = builder.Build([Printer(first)], first).Find(Ip)!;

        var back = first.AddSeconds(32);
        builder.Build([], back);
        back = back.AddSeconds(32);
        var after = builder.Build([Printer(back)], back).Find(Ip)!;

        Assert.IsTrue(after.IsNew);
        Assert.AreEqual(back, after.FirstSeen);
        Assert.AreNotEqual(before.CacheKey, after.CacheKey);
    }

    [TestMethod]
    public void SeveralRecordsOnOneAddress_AreOneDeviceWithEveryService()
    {
        var inventory = new InventoryBuilder().Build(
        [
            Records.Record("Printer", Ip, ("_ipp._tcp", 631, null), ("_http._tcp", 80, null)),
            Records.Record("Printer scanner", Ip, ("_http._tcp", 80, null)),
        ], Start);

        var device = inventory.Devices.Single();
        Assert.HasCount(3, device.Services);
        Assert.AreEqual(3, inventory.ServiceCount);
        CollectionAssert.AreEquivalent(
            new[] { "Printer", "Printer", "Printer scanner" },
            device.Services.Select(s => s.RecordName).ToList());
    }

    [TestMethod]
    public void Snapshot_IsUntouchedByLaterChangesToTheRecords()
    {
        var record = Records.Record("Printer", Ip, ("_ipp._tcp", 631, new() { ["ty"] = "Example" }));
        var snapshot = new InventoryBuilder().Build([record], Start);

        record.Endpoints[0].Properties["ty"] = "Changed";
        record.Endpoints[0].Properties["added"] = "1";
        record.Endpoints.Clear();
        record.LastSeen = Start.AddHours(1);

        var service = snapshot.Devices.Single().Services.Single();
        Assert.AreEqual("Example", service.Properties["ty"]);
        Assert.HasCount(1, service.Properties);
        Assert.AreEqual(Start, snapshot.Devices.Single().LastSeen);
    }

    [TestMethod]
    public void ToDeviceInfo_CarriesEveryEndpointWithItsOwnProperties()
    {
        var device = new InventoryBuilder().Build(
        [
            Records.Record("Example", Ip, ("_http._tcp", 80, null), ("_googlecast._tcp", 8009, new() { ["fn"] = "Living Room TV" })),
            Records.Record("Example two", Ip, ("_airplay._tcp", 7000, new() { ["model"] = "Example" })),
        ], Start).Devices.Single();

        var info = device.ToDeviceInfo();

        Assert.AreEqual(Ip, info.IPAddress);
        Assert.AreEqual("Living Room TV", info.Name);
        CollectionAssert.AreEquivalent(new[] { 80, 7000, 8009 }, info.Endpoints.Select(e => e.Port).ToList());
        Assert.AreEqual("Example", info.Endpoints.Single(e => e.Port == 7000).Properties["model"]);
        Assert.IsTrue(info.Endpoints.Any(e => e.ServiceType == info.ServiceType && e.Port == info.Port));
    }

    [TestMethod]
    public void RecordWithoutEndpoints_StillAppears()
    {
        var device = new InventoryBuilder().Build([Records.Record("Example", Ip)], Start).Devices.Single();

        Assert.AreEqual("Example", device.Name);
        Assert.IsEmpty(device.Services);
        Assert.AreEqual(DeviceCategory.Other, device.Category);
        Assert.IsEmpty(device.ToDeviceInfo().Endpoints);
    }

    [TestMethod]
    public void DevicesFoundRightAfterAStall_AreNotNew()
    {
        var builder = new InventoryBuilder();
        DeviceInfo[] none = [];
        DeviceInfo[] one = [Records.Record("Printer", Ip, ("_ipp._tcp", 631, null))];
        for (var scan = 0; scan < 4; scan++)
        {
            builder.Build(none, Start.AddSeconds(32 * scan));
        }

        var wokeAt = Start.AddHours(8);
        builder.Build(none, wokeAt);
        Assert.IsFalse(builder.Build(one, wokeAt.AddSeconds(32)).Find(Ip)!.IsNew);
        builder.Build(none, wokeAt.AddSeconds(64));
        Assert.IsTrue(builder.Build(one, wokeAt.AddSeconds(96)).Find(Ip)!.IsNew);
    }

    [TestMethod]
    public void MalformedAnswers_DoNotStopTheSnapshot()
    {
        // A TXT key without "=" has a null value, and an answer can lack a name or an address.
        var inventory = new InventoryBuilder().Build(
        [
            Records.Record("Example", Ip, ("_airplay._tcp", 7000, new() { ["model"] = null! })),
            Records.Record(null!, "192.0.2.22", ("_ipp._tcp", 631, null)),
            Records.Record("No address", null!, ("_ipp._tcp", 631, null)),
        ], Start);

        CollectionAssert.AreEquivalent(new[] { Ip, "192.0.2.22" }, inventory.Devices.Select(d => d.IPAddress).ToList());
        Assert.AreEqual("", inventory.Find(Ip)!.Services.Single().Properties["model"]);
        Assert.AreEqual("Printer .22", inventory.Find("192.0.2.22")!.Name);
    }

    [TestMethod]
    public void SearchText_CoversNamesAddressServicesAndTxtRecords()
    {
        var device = new InventoryBuilder().Build(
            [Records.Record("RINCON_EXAMPLE", Ip, ("_smb._tcp", 445, new() { ["Room"] = "Kitchen" }))], Start).Devices.Single();

        foreach (var term in new[] { "rincon_example", Ip, "_smb", "file sharing", "room", "kitchen" })
        {
            Assert.Contains(term, device.SearchText);
        }
    }

    [TestMethod]
    public void Devices_AreOrderedByCategoryThenName()
    {
        var inventory = new InventoryBuilder().Build(
        [
            Records.Record("Zed", "192.0.2.1", ("_ipp._tcp", 631, null)),
            Records.Record("beta", "192.0.2.2", ("_airplay._tcp", 7000, null)),
            Records.Record("Alpha", "192.0.2.3", ("_airplay._tcp", 7000, null)),
        ], Start);

        CollectionAssert.AreEqual(new[] { "Alpha", "beta", "Zed" }, inventory.Devices.Select(d => d.Name).ToList());
    }
}
