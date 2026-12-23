using mDNSDiscovery.Tests.Fakes;
using mDNSDiscovery.WebApp.Services.Inventory;

namespace mDNSDiscovery.Tests.Inventory;

[TestClass]
public sealed class DeviceFilterTests
{
    private static readonly IReadOnlyList<InventoryDevice> Devices = new InventoryBuilder().Build(
    [
        Records.RecordAt(Records.Start, "Sony TV", "192.0.2.10", ("_airplay._tcp", 7000, new() { ["Room"] = "Kitchen" })),
        Records.RecordAt(Records.Start.AddSeconds(-5), "Example Speaker", "192.0.2.9", ("_raop._tcp", 7000, null)),
        Records.RecordAt(Records.Start.AddSeconds(-9), "Printer", "2001:db8::5", ("_ipp._tcp", 631, null)),
    ], Records.Start).Devices;

    private static List<string> Names(DeviceFilter filter)
        => [.. filter.Apply(Devices).SelectMany(g => g).Select(d => d.Name)];

    [TestMethod]
    public void Default_GroupsByCategoryThenName()
    {
        CollectionAssert.AreEqual(
            new[] { DeviceCategory.Media, DeviceCategory.Printers },
            new DeviceFilter().Apply(Devices).Select(g => g.Key).ToList());
        CollectionAssert.AreEqual(new[] { "Example Speaker", "Sony TV", "Printer" }, Names(new()));
    }

    [TestMethod]
    [DataRow(DeviceSort.NameDescending, "Sony TV,Example Speaker,Printer")]
    [DataRow(DeviceSort.IPAddress, "Example Speaker,Sony TV,Printer")]
    [DataRow(DeviceSort.LastSeen, "Sony TV,Example Speaker,Printer")]
    [DataRow(DeviceSort.LastSeenOldest, "Example Speaker,Sony TV,Printer")]
    [DataRow(DeviceSort.Vendor, "Example Speaker,Sony TV,Printer")]
    public void Sort_AppliesWithinEachCategory(DeviceSort sort, string expected)
        => Assert.AreEqual(expected, string.Join(',', Names(new() { Sort = sort })));

    [TestMethod]
    public void Filters_Combine()
    {
        CollectionAssert.AreEqual(new[] { "Sony TV" }, Names(new() { Search = "  KITCHEN " }));
        CollectionAssert.AreEqual(new[] { "Printer" }, Names(new() { Category = DeviceCategory.Printers }));
        CollectionAssert.AreEqual(new[] { "Sony TV" }, Names(new() { Vendor = "Sony" }));
        CollectionAssert.AreEqual(new[] { "Printer" }, Names(new() { DeviceType = "Printer" }));
        Assert.IsEmpty(Names(new() { Vendor = "Sony", Category = DeviceCategory.Printers }));
    }

    [TestMethod]
    public void Addresses_SortByValueWithIPv4First()
    {
        string[] addresses = ["2001:db8::1", "192.0.2.10", "192.0.2.9"];
        CollectionAssert.AreEqual(
            new[] { "192.0.2.9", "192.0.2.10", "2001:db8::1" },
            addresses.Order(IPAddressComparer.Instance).ToList());
    }
}
