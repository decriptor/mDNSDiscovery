using mDNSDiscovery.WebApp.Services;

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
}
