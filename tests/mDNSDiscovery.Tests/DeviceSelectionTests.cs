using mDNSDiscovery.Tests.Fakes;
using mDNSDiscovery.WebApp.Services;
using mDNSDiscovery.WebApp.Services.Inventory;

namespace mDNSDiscovery.Tests;

[TestClass]
public sealed class DeviceSelectionTests
{
    [TestMethod]
    [DataRow("Living_Room_TV_192.0.2.20", "192.0.2.20")]
    [DataRow("Printer_2001:db8::5", "2001:db8::5")]
    public void LegacyId_GivesTheAddress(string id, string expected)
    {
        Assert.IsTrue(DeviceSelection.TryParseLegacyId(id, out var ip));
        Assert.AreEqual(expected, ip);
    }

    [TestMethod]
    [DataRow("Living_Room")]
    [DataRow("192.0.2.20")]
    [DataRow("")]
    [DataRow(null)]
    public void LegacyId_WithoutNameAndAddress_IsRejected(string? id)
        => Assert.IsFalse(DeviceSelection.TryParseLegacyId(id, out _));

    [TestMethod]
    [DataRow("192.0.2.1", "_http._tcp", 8080, "http://192.0.2.1:8080")]
    [DataRow("192.0.2.1", "_https._tcp", 8443, "https://192.0.2.1:8443")]
    [DataRow("192.0.2.1", "_ssh._tcp", 22, "http://192.0.2.1")]
    [DataRow("192.0.2.1", "_http._tcp", 0, "http://192.0.2.1")]
    [DataRow("2001:db8::5", "_http._tcp", 80, "http://[2001:db8::5]:80")]
    public void WebAddress_UsesTheWebServiceOrThePlainAddress(string ip, string type, int port, string expected)
    {
        var inventory = new InventoryBuilder().Build([Records.Record("Example", ip, (type, port, null))], Records.Start);
        Assert.AreEqual(expected, DeviceSelection.WebAddress(inventory.Find(ip)!));
    }
}
