using System.Net;
using System.Text;
using CardExchange.API.Services.Maps;
using FluentAssertions;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace CardExchange.Tests.Services;

/// <summary>Ricerca indirizzi dal nostro server: risposte salvate, limite per utente, chiave mai al browser.</summary>
public class GeocodingProxyTests
{
    private class FakeHttp : IHttpClientFactory
    {
        public List<string> Urls { get; } = new();
        public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
        public HttpClient CreateClient(string name) => new(new Handler(this));
        private class Handler : HttpMessageHandler
        {
            private readonly FakeHttp _o;
            public Handler(FakeHttp o) => _o = o;
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct)
            {
                _o.Urls.Add(r.RequestUri!.ToString());
                return Task.FromResult(new HttpResponseMessage(_o.Status) { Content = new StringContent("[{\"lat\":\"45.46\",\"lon\":\"9.18\",\"display_name\":\"Milano\"}]", Encoding.UTF8, "application/json") });
            }
        }
    }

    private static GeocodingProxy Proxy(FakeHttp http, MapsOptions? options = null) =>
        new(http, new MemoryCache(new MemoryCacheOptions()), Options.Create(options ?? new MapsOptions { MinIntervalMs = 0 }), NullLogger<GeocodingProxy>.Instance);

    [Fact]
    public async Task SameSearch_AsksTheProviderOnce()
    {
        var http = new FakeHttp();
        var proxy = Proxy(http);

        var a = await proxy.SearchAsync("Milano", "it", 5, "it", default);
        var b = await proxy.SearchAsync("  Milano ", "it", 5, "it", default);
        var c = await proxy.SearchAsync("milano", "it", 5, "it", default);

        a.StatusCode.Should().Be(200);
        b.Json.Should().Be(a.Json);
        c.Json.Should().Be(a.Json);
        http.Urls.Should().ContainSingle().Which.Should().Contain("search?q=Milano").And.Contain("countrycodes=it").And.Contain("accept-language=it");
    }

    [Fact]
    public async Task ProviderKeyAndContact_GoOnlyToTheProvider_ReverseIsRounded()
    {
        var http = new FakeHttp();
        var proxy = Proxy(http, new MapsOptions { MinIntervalMs = 0, GeocodingBaseUrl = "https://eu1.example.com/v1/", GeocodingApiKey = "segreta", ContactEmail = "ops@example.com" });

        await proxy.ReverseAsync(45.464211, 9.189982, 12, "en", default);
        await proxy.ReverseAsync(45.46418, 9.19001, 12, "en", default);   // stessa zona a 4 decimali

        http.Urls.Should().ContainSingle();
        http.Urls[0].Should().StartWith("https://eu1.example.com/v1/reverse?lat=45.4642&lon=9.19&zoom=12")
            .And.Contain("key=segreta").And.Contain("email=ops%40example.com");
    }

    [Fact]
    public async Task ProviderErrors_AreNotSaved()
    {
        var http = new FakeHttp { Status = HttpStatusCode.ServiceUnavailable };
        var proxy = Proxy(http);

        (await proxy.SearchAsync("Torino", null, 5, "it", default)).StatusCode.Should().Be(502);
        http.Status = HttpStatusCode.OK;
        (await proxy.SearchAsync("Torino", null, 5, "it", default)).StatusCode.Should().Be(200);
        http.Urls.Should().HaveCount(2);
    }

    [Fact]
    public void PerClientLimit_ResetsEveryMinute()
    {
        var proxy = Proxy(new FakeHttp(), new MapsOptions { PerClientPerMinute = 3 });
        var now = new DateTime(2026, 12, 3, 10, 0, 5, DateTimeKind.Utc);
        Enumerable.Range(0, 3).Select(_ => proxy.IsThrottled("1.2.3.4", now)).ToList().Should().AllBeEquivalentTo(false);
        proxy.IsThrottled("1.2.3.4", now).Should().BeTrue();
        proxy.IsThrottled("5.6.7.8", now).Should().BeFalse("ogni indirizzo ha il suo limite");
        proxy.IsThrottled("1.2.3.4", now.AddMinutes(1)).Should().BeFalse();
    }

    [Fact]
    public async Task OneRequestPerSecond_ForTheWholeApp()
    {
        var http = new FakeHttp();
        var proxy = Proxy(http, new MapsOptions { MinIntervalMs = 300 });
        var sw = System.Diagnostics.Stopwatch.StartNew();
        await Task.WhenAll(proxy.SearchAsync("Roma", null, 5, "it", default), proxy.SearchAsync("Napoli", null, 5, "it", default), proxy.SearchAsync("Bari", null, 5, "it", default));
        sw.ElapsedMilliseconds.Should().BeGreaterThanOrEqualTo(550, "tre richieste diverse in fila, almeno 300 ms tra una e l'altra");
        http.Urls.Should().HaveCount(3);
    }
}
