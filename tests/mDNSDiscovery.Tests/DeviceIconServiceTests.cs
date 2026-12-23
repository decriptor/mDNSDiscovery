using System.Net;
using System.Net.Http.Headers;
using mDNSDiscovery.Tests.Fakes;
using mDNSDiscovery.WebApp.Services;
using mDNSDiscovery.WebApp.Services.Inventory;
using Microsoft.Extensions.Logging.Abstractions;

namespace mDNSDiscovery.Tests;

[TestClass]
public sealed class DeviceIconServiceTests
{
    private readonly Clock _clock = new();
    private readonly Handler _handler = new();
    private readonly DeviceIconService _icons;

    public DeviceIconServiceTests()
        => _icons = new(new Factory(_handler), NullLogger<DeviceIconService>.Instance, _clock);

    private static InventoryDevice Device(string ip = "192.0.2.1", DateTime? seen = null)
        => new InventoryBuilder().Build(
            [Records.Record("Example", ip, ("_googlecast._tcp", 8009, new() { ["ic"] = "/icon.png" }))], seen ?? Records.Start).Devices[0];

    private static HttpResponseMessage Response(int bytes, string type) => new(HttpStatusCode.OK)
    {
        Content = new ByteArrayContent(new byte[bytes]) { Headers = { ContentType = new MediaTypeHeaderValue(type) } },
    };

    [TestMethod]
    public async Task Image_IsKept()
    {
        _handler.Respond = _ => Response(3, "image/png");

        Assert.IsTrue(_icons.ShouldFetch(Device()));
        Assert.IsTrue(await _icons.FetchAsync(Device()));
        Assert.AreEqual("data:image/png;base64,AAAA", _icons.GetCachedIcon(Device()));
        Assert.IsFalse(_icons.ShouldFetch(Device()));
    }

    [TestMethod]
    [DataRow(DeviceIconService.MaxBytes + 1, "image/png")]
    [DataRow(3, "text/html")]
    [DataRow(0, "image/png")]
    public async Task AnythingElse_IsRejectedAndRetriedLater(int bytes, string type)
    {
        _handler.Respond = _ => Response(bytes, type);

        Assert.IsFalse(await _icons.FetchAsync(Device()));
        Assert.IsNull(_icons.GetCachedIcon(Device()));
        Assert.IsFalse(_icons.ShouldFetch(Device()));
        _clock.Now += TimeSpan.FromMinutes(6);
        Assert.IsTrue(_icons.ShouldFetch(Device()));
    }

    [TestMethod]
    public async Task HttpsFailure_FallsBackToHttp()
    {
        _handler.Respond = r => r.RequestUri!.Scheme == "https" ? throw new HttpRequestException("no TLS") : Response(3, "image/png");
        Assert.IsTrue(await _icons.FetchAsync(Device()));
    }

    [TestMethod]
    public async Task AnotherDeviceOnTheSameAddress_DoesNotInheritTheIcon()
    {
        _handler.Respond = _ => Response(3, "image/png");
        await _icons.FetchAsync(Device());
        Assert.IsNull(_icons.GetCachedIcon(Device(seen: Records.Start.AddHours(1))));
    }

    [TestMethod]
    [DataRow("127.0.0.1")]
    [DataRow("::1")]
    public void ThisMachine_IsNeverAsked(string ip) => Assert.IsFalse(_icons.ShouldFetch(Device(ip)));

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = Records.Start;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class Factory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }

    private sealed class Handler : HttpMessageHandler
    {
        public Func<HttpRequestMessage, HttpResponseMessage> Respond { get; set; } = _ => new(HttpStatusCode.NotFound);

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(Respond(request));
    }
}
