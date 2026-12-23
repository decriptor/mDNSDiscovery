using mDNSDiscovery.Tests.Fakes;
using mDNSDiscovery.WebApp.Services.Inventory;

namespace mDNSDiscovery.Tests.Inventory;

[TestClass]
public sealed class DeviceClassifierTests
{
    private const string Ip = "192.0.2.31";

    private static InventoryDevice Classify(params DeviceInfo[] records)
        => new InventoryBuilder().Build(records, Records.Start).Devices.Single();

    private static InventoryDevice ClassifyServices(string name, params string[] types)
        => Classify(Records.Record(name, Ip, [.. types.Select(t => (t, 80, (Dictionary<string, string>?)null))]));

    [TestMethod]
    [DataRow("_ipp._tcp", DeviceCategory.Printers)]
    [DataRow("_printer._tcp", DeviceCategory.Printers)]
    [DataRow("_googlecast._tcp", DeviceCategory.Media)]
    [DataRow("_sonos._tcp", DeviceCategory.Media)]
    [DataRow("_spotify-connect._tcp", DeviceCategory.Media)]
    [DataRow("_roku-rcp._tcp", DeviceCategory.Media)]
    [DataRow("_ecp._tcp", DeviceCategory.Media)]
    [DataRow("_ssh._tcp,_airplay._tcp", DeviceCategory.ComputersAndPhones)]
    [DataRow("_sftp-ssh._tcp,_companion-link._tcp", DeviceCategory.ComputersAndPhones)]
    [DataRow("_airplay._tcp", DeviceCategory.Media)]
    [DataRow("_raop._tcp,_companion-link._tcp", DeviceCategory.Media)]
    [DataRow("_hap._tcp", DeviceCategory.SmartHome)]
    [DataRow("_homekit._tcp", DeviceCategory.SmartHome)]
    [DataRow("_hue._tcp", DeviceCategory.SmartHome)]
    [DataRow("_matter._tcp", DeviceCategory.SmartHome)]
    [DataRow("_matterc._udp", DeviceCategory.SmartHome)]
    [DataRow("_smb._tcp", DeviceCategory.Storage)]
    [DataRow("_smb._tcp,_ssh._tcp", DeviceCategory.Storage)]
    [DataRow("_smb._tcp,_companion-link._tcp", DeviceCategory.ComputersAndPhones)]
    [DataRow("_companion-link._tcp", DeviceCategory.ComputersAndPhones)]
    [DataRow("_ssh._tcp", DeviceCategory.ComputersAndPhones)]
    [DataRow("_http._tcp", DeviceCategory.Other)]
    [DataRow("_ipp._tcp,_airplay._tcp,_smb._tcp", DeviceCategory.Printers)]
    public void Category_FollowsServiceRulesInOrder(string types, DeviceCategory expected)
        => Assert.AreEqual(expected, ClassifyServices("Example", types.Split(',')).Category);

    [TestMethod]
    [DataRow("Hallway Printer", DeviceCategory.Printers)]
    [DataRow("Bedroom TV", DeviceCategory.Media)]
    [DataRow("office-nas", DeviceCategory.Storage)]
    [DataRow("Garden Camera", DeviceCategory.SmartHome)]
    [DataRow("Example MacBook", DeviceCategory.ComputersAndPhones)]
    [DataRow("Atvantage", DeviceCategory.Other)]
    [DataRow("Dynastic", DeviceCategory.Other)]
    public void Category_FallsBackToWholeWordsInTheName(string name, DeviceCategory expected)
        => Assert.AreEqual(expected, ClassifyServices(name, "_http._tcp").Category);

    [TestMethod]
    [DataRow("model", "MacBookPro18,3", DeviceCategory.ComputersAndPhones)]
    [DataRow("rpMd", "iPhone15,2", DeviceCategory.ComputersAndPhones)]
    [DataRow("RPMD", "iMac21,1", DeviceCategory.ComputersAndPhones)]
    [DataRow("am", "AppleTV11,1", DeviceCategory.Media)]
    [DataRow("md", "AudioAccessory5,1", DeviceCategory.Media)]
    [DataRow("model", "HomePod", DeviceCategory.Media)]
    public void Category_AppleModelDecidesBetweenIdenticalServices(string key, string model, DeviceCategory expected)
    {
        // The model sits on the second service, so reading only the first would miss it.
        var device = Classify(Records.Record("Example", Ip,
            ("_airplay._tcp", 7000, null),
            ("_companion-link._tcp", 49152, new() { [key] = model })));

        Assert.AreEqual(expected, device.Category);
    }

    [TestMethod]
    public void Category_ConflictingAppleModels_UsesServices()
    {
        var device = Classify(Records.Record("Example", Ip,
            ("_airplay._tcp", 7000, new() { ["model"] = "MacBookPro18,3" }),
            ("_raop._tcp", 7000, new() { ["am"] = "AppleTV11,1" })));

        Assert.AreEqual(DeviceCategory.Media, device.Category);
    }

    [TestMethod]
    public void Category_SambaPosingAsAMac_IsStorage()
    {
        // "MacSamba" is Samba's default model string, not Apple hardware.
        var device = Classify(Records.Record("NAS", Ip,
            ("_smb._tcp", 445, null),
            ("_device-info._tcp", 0, new() { ["model"] = "MacSamba" })));

        Assert.AreEqual(DeviceCategory.Storage, device.Category);
    }

    [TestMethod]
    public void Name_ChromecastFriendlyNameWins()
    {
        var device = Classify(
            Records.Record("A Better Record Name", Ip, ("_http._tcp", 80, null)),
            Records.Record("Chromecast-0123456789abcdef0123456789abcdef", Ip,
                ("_googlecast._tcp", 8009, new() { ["fn"] = "Living Room TV" })));

        Assert.AreEqual("Living Room TV", device.Name);
        CollectionAssert.Contains(device.RawNames.ToList(), "Chromecast-0123456789abcdef0123456789abcdef");
    }

    [TestMethod]
    public void Name_RemovesHexPrefixBeforeSorting()
    {
        var device = Classify(
            Records.Record("001122334455@Zebra", Ip, ("_raop._tcp", 7000, null)),
            Records.Record("Office Speaker", Ip, ("_airplay._tcp", 7000, null)));

        Assert.AreEqual("Office Speaker", device.Name);
    }

    [TestMethod]
    public void Name_RemovesSleepProxyRank()
        => Assert.AreEqual("Living Room", ClassifyServices("70-35-60-63.1 Living Room", "_sleep-proxy._udp").Name);

    [TestMethod]
    [DataRow("RINCON_EXAMPLE01400", "_sonos._tcp", "Sonos speaker .31")]
    [DataRow("9f1c2d3e-0000-4000-8000-0123456789ab", "_ssh._tcp", "SSH Server .31")]
    [DataRow("0123456789ab", "_http._tcp", "Network Device .31")]
    public void Name_IdsBecomeADescription(string raw, string type, string expected)
        => Assert.AreEqual(expected, ClassifyServices(raw, type).Name);

    [TestMethod]
    public void Identity_DoesNotDependOnRecordOrderOrFreshness()
    {
        DeviceInfo[] records =
        [
            Records.RecordAt(Records.Start, "Beta", Ip, ("_smb._tcp", 445, null)),
            Records.RecordAt(Records.Start.AddSeconds(-20), "Alpha", Ip, ("_airplay._tcp", 7000, new() { ["manufacturer"] = "Sony" })),
        ];

        var forward = Classify(records);
        var backward = Classify([.. records.Reverse()]);

        Assert.AreEqual("Alpha", forward.Name);
        Assert.AreEqual(forward.Name, backward.Name);
        Assert.AreEqual(forward.Category, backward.Category);
        Assert.AreEqual(forward.Vendor, backward.Vendor);
        Assert.AreEqual(forward.DeviceType, backward.DeviceType);
        CollectionAssert.AreEqual(
            forward.Services.Select(s => s.ServiceType).ToList(),
            backward.Services.Select(s => s.ServiceType).ToList());
    }

    [TestMethod]
    public void FriendlyName_CoversTheWholeCatalog()
    {
        foreach (var type in ServiceCatalog.Default)
        {
            var name = ServiceNames.Friendly(type);
            Assert.DoesNotContain("_", name, type);
            Assert.IsTrue(ServiceNames.IsKnown(type), $"{type} has no friendly name");
        }
    }

    [TestMethod]
    [DataRow("_googlecast._tcp.local.", "Chromecast")]
    [DataRow("_airplay._tcp.local.", "AirPlay")]
    [DataRow("_smb._tcp.local.", "File sharing")]
    [DataRow("_example-thing._udp.local.", "example-thing")]
    [DataRow("_example._tcp.local.", "example")]
    public void FriendlyName_KnownAndUnknownTypes(string type, string expected)
        => Assert.AreEqual(expected, ServiceNames.Friendly(type));
}
