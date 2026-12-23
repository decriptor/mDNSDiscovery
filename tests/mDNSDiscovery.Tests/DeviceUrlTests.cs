using mDNSDiscovery.WebApp.Services;

namespace mDNSDiscovery.Tests;

[TestClass]
public sealed class DeviceUrlTests
{
    [TestMethod]
    [DataRow("192.0.2.1", 80, "/info", false, "http://192.0.2.1:80/info")]
    [DataRow("192.0.2.1", 8443, "setup", true, "https://192.0.2.1:8443/setup")]
    [DataRow("192.0.2.1", null, null, false, "http://192.0.2.1")]
    [DataRow("192.0.2.1", 0, "/", false, "http://192.0.2.1/")]
    [DataRow("2001:db8::5", 80, "/", false, "http://[2001:db8::5]:80/")]
    public void For_BuildsTheUrl(string ip, int? port, string? path, bool secure, string expected)
        => Assert.AreEqual(expected, DeviceUrl.For(ip, port, path, secure));

    [TestMethod]
    [DataRow("@evil.example/")]
    [DataRow(".evil.example/")]
    [DataRow("//evil.example/")]
    [DataRow("\\\\evil.example/")]
    public void For_KeepsTheHostWhateverThePath(string path)
        => Assert.AreEqual("192.0.2.1", new Uri(DeviceUrl.For("192.0.2.1", 80, path)).Host);

    [TestMethod]
    [DataRow("192.0.2.1", true)]
    [DataRow("169.254.10.20", true)]
    [DataRow("2001:db8::5", true)]
    [DataRow("127.0.0.1", false)]
    [DataRow("127.8.8.8", false)]
    [DataRow("::1", false)]
    [DataRow("::ffff:127.0.0.1", false)]
    [DataRow("0.0.0.0", false)]
    [DataRow("::", false)]
    [DataRow("::ffff:0.0.0.0", false)]
    [DataRow("224.0.0.251", false)]
    [DataRow("255.255.255.255", false)]
    [DataRow("ff02::fb", false)]
    [DataRow("169.254.169.254", false)]
    [DataRow("::ffff:169.254.169.254", false)]
    [DataRow("not an address", false)]
    [DataRow(null, false)]
    public void IsAnotherDevice_RulesOutThisMachineAndSpecialAddresses(string? ip, bool expected)
        => Assert.AreEqual(expected, DeviceUrl.IsAnotherDevice(ip));

    [TestMethod]
    public void IsAnotherDevice_RulesOutEveryAddressOfThisMachine()
    {
        foreach (var address in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces()
            .SelectMany(n => n.GetIPProperties().UnicastAddresses).Select(a => a.Address))
        {
            Assert.IsFalse(DeviceUrl.IsAnotherDevice(address.ToString()));
            Assert.IsFalse(DeviceUrl.IsAnotherDevice(address.MapToIPv6().ToString()));
        }
    }

    [TestMethod]
    [DataRow("http://192.0.2.1/admin", true)]
    [DataRow("HTTPS://printer.local/", true)]
    [DataRow("javascript:alert(1)", false)]
    [DataRow(" javascript:alert(1)", false)]
    [DataRow("data:text/html,x", false)]
    [DataRow("//evil.example/", false)]
    [DataRow("/admin", false)]
    [DataRow(null, false)]
    public void IsWebLink_AllowsOnlyWebAddresses(string? url, bool expected)
        => Assert.AreEqual(expected, DeviceUrl.IsWebLink(url));
}
