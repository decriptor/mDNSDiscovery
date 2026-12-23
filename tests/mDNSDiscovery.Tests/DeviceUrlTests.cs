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
