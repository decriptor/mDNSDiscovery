using mDNSDiscovery.Tests.Fakes;
using mDNSDiscovery.WebApp.Services.Inventory;

namespace mDNSDiscovery.Tests.Inventory;

[TestClass]
public sealed class SubnetTests
{
    [TestMethod]
    [DataRow("192.0.2.31", "192.0.2.0/24")]
    [DataRow("2001:db8::5", "IPv6")]
    public void NameFor_GroupsAddresses(string ip, string expected) => Assert.AreEqual(expected, Subnet.NameFor(ip));

    [TestMethod]
    public void Group_PutsTheLargestFirstWithAddressesInOrder()
    {
        string[] addresses = ["2001:db8::1", "198.51.100.7", "192.0.2.10", "192.0.2.9"];
        var devices = new InventoryBuilder()
            .Build(addresses.Select(ip => Records.Record("Example", ip, ("_ipp._tcp", 631, null))), Records.Start).Devices;

        var subnets = Subnet.Group(devices);

        CollectionAssert.AreEqual(new[] { "192.0.2.0/24", "198.51.100.0/24", "IPv6" }, subnets.Select(s => s.Name).ToList());
        CollectionAssert.AreEqual(new[] { "192.0.2.9", "192.0.2.10" }, subnets[0].Devices.Select(d => d.IPAddress).ToList());
        Assert.AreEqual(2, subnets[0].ServiceCount);
    }
}
