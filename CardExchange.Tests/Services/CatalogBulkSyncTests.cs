using System.Net;
using System.Text;
using CardExchange.API.DTOs.Scryfall;
using CardExchange.API.DTOs.YuGiOh;
using CardExchange.API.Services;
using CardExchange.API.Services.Catalog.Bulk;
using CardExchange.Core.Entities;
using CardExchange.Infrastructure.Data;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace CardExchange.Tests.Services;

/// <summary>Recupero notturno del catalogo completo: fonti finte, nessuna chiamata reale.</summary>
public class CatalogBulkSyncTests : IDisposable
{
    private readonly ApplicationDbContext _db = new(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    public void Dispose() => _db.Dispose();

    /// <summary>Risponde in base all'indirizzo richiesto.</summary>
    private class FakeHttp : IHttpClientFactory
    {
        private readonly Func<string, string> _respond;
        public List<string> Requests { get; } = new();
        public FakeHttp(Func<string, string> respond) => _respond = respond;
        public HttpClient CreateClient(string name) => new(new Handler(this));

        private class Handler : HttpMessageHandler
        {
            private readonly FakeHttp _owner;
            public Handler(FakeHttp owner) => _owner = owner;
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
            {
                var url = request.RequestUri!.ToString();
                _owner.Requests.Add(url);
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(_owner._respond(url), Encoding.UTF8, "application/json") });
            }
        }
    }

    private static string MagicCard(string id, string name, string set, string eur, bool digital = false) =>
        "{\"id\":\"" + id + "\",\"name\":\"" + name + "\",\"set\":\"" + set + "\",\"set_name\":\"Set " + set
        + "\",\"collector_number\":\"1\",\"rarity\":\"rare\",\"digital\":" + (digital ? "true" : "false")
        + ",\"prices\":{\"eur\":\"" + eur + "\",\"usd\":\"1.00\"}}";

    private MagicBulkSource Magic(FakeHttp http)
    {
        var real = new ScryfallService(new HttpClient(), new MemoryCache(new MemoryCacheOptions()), NullLogger<ScryfallService>.Instance);
        var api = new Mock<IScryfallService>();
        api.Setup(a => a.GetAllSetsAsync()).ReturnsAsync(new List<ScryfallSet> { new() { Id = "s1", Code = "mkm", Name = "Murders at Karlov Manor" } });
        api.Setup(a => a.MapScryfallToCardInfo(It.IsAny<ScryfallCard>(), It.IsAny<CardInfo>()))
            .Callback<ScryfallCard, CardInfo>((c, ci) => real.MapScryfallToCardInfo(c, ci));
        api.Setup(a => a.MapScryfallToCardSet(It.IsAny<ScryfallSet>(), It.IsAny<CardSet>()))
            .Callback<ScryfallSet, CardSet>((s, cs) => real.MapScryfallToCardSet(s, cs));
        return new MagicBulkSource(_db, http, api.Object, NullLogger<MagicBulkSource>.Instance);
    }

    [Fact]
    public async Task Magic_ReadsTheWholeFile_SkipsDigital_UpdatesPricesOnTheNextNight()
    {
        var eur = "2.50";
        var http = new FakeHttp(url => url == MagicBulkSource.BulkInfoUrl
            ? """{"download_uri":"https://data.scryfall.io/default-cards/test.json"}"""
            : "[" + string.Join(",",
                MagicCard("a1", "Lightning Bolt", "mkm", eur),
                MagicCard("a2", "Counterspell", "otj", "1.00"),        // set non nell'elenco: creato al volo
                MagicCard("a3", "Arena Only", "mkm", "0.10", digital: true)) + "]");
        var source = Magic(http);

        var first = await source.SyncAsync();
        first.Should().Be(new BulkSyncResult(2, 2, 0));
        (await _db.CardInfos.CountAsync()).Should().Be(2, "la carta solo digitale non entra");
        (await _db.CardSets.Select(s => s.Code).OrderBy(c => c).ToListAsync()).Should().Equal("MKM", "OTJ");
        http.Requests.Should().HaveCount(2, "una richiesta per l'indice e una per il file completo");

        eur = "4.00";
        var second = await source.SyncAsync();
        second.Should().Be(new BulkSyncResult(2, 0, 1));
        (await _db.CardInfos.SingleAsync(c => c.ScryfallId == "a1")).PriceEur.Should().Be(4.00m);
        (await _db.CardInfos.CountAsync()).Should().Be(2, "nessun doppione");
    }

    [Fact]
    public async Task Magic_ReadsTheCompressedJsonLinesFile()
    {
        var lines = MagicCard("b1", "Shock", "mkm", "0.20") + "\n" + MagicCard("b2", "Opt", "mkm", "0.10") + "\n";
        var gz = new MemoryStream();
        using (var z = new System.IO.Compression.GZipStream(gz, System.IO.Compression.CompressionLevel.Fastest, leaveOpen: true))
            z.Write(Encoding.UTF8.GetBytes(lines));
        gz.Position = 0;

        var cards = new List<ScryfallCard?>();
        await foreach (var c in MagicBulkSource.ReadCardsAsync(gz, "https://data.scryfall.io/default-cards/default-cards-1.jsonl.gz")) cards.Add(c);

        cards.Select(c => c!.Name).Should().Equal("Shock", "Opt");
    }

    [Fact]
    public async Task YuGiOh_OneRequestForTheWholeDatabase()
    {
        var http = new FakeHttp(_ => """
            {"data":[
              {"id":89631139,"name":"Blue-Eyes White Dragon","type":"Normal Monster","card_sets":[{"set_name":"Legend of Blue Eyes","set_code":"LOB-EN001","set_rarity":"Ultra Rare"}],"card_prices":[{"cardmarket_price":"3.10","tcgplayer_price":"5.00"}]},
              {"id":46986414,"name":"Dark Magician","type":"Normal Monster","card_prices":[{"cardmarket_price":"1.20"}]}
            ]}
            """);
        var real = new YuGiOhService(new HttpClient(), new MemoryCache(new MemoryCacheOptions()), NullLogger<YuGiOhService>.Instance);
        var api = new Mock<IYuGiOhService>();
        api.Setup(a => a.MapToCardInfo(It.IsAny<YuGiOhCard>(), It.IsAny<CardInfo>()))
            .Callback<YuGiOhCard, CardInfo>((c, ci) => real.MapToCardInfo(c, ci));

        var result = await new YuGiOhBulkSource(_db, http, api.Object, NullLogger<YuGiOhBulkSource>.Instance).SyncAsync();

        result.Created.Should().Be(2);
        http.Requests.Should().ContainSingle().Which.Should().Be(YuGiOhBulkSource.AllCardsUrl);
        var sets = await _db.CardSets.Select(s => s.YuGiOhSetCode).ToListAsync();
        sets.Should().BeEquivalentTo(new[] { "LOB-EN001", "MISC" });
    }

    private class FakeSource : IBulkCatalogSource
    {
        public string Key { get; init; } = "";
        public bool Fail { get; init; }
        public Task<BulkSyncResult> SyncAsync(CancellationToken ct = default) =>
            Fail ? throw new HttpRequestException("non risponde") : Task.FromResult(new BulkSyncResult(10, 3, 2));
    }

    [Fact]
    public async Task OneGameFailing_DoesNotStopTheOthers_AndEveryRunIsRecorded()
    {
        var sync = new CatalogBulkSync(_db, new IBulkCatalogSource[] { new FakeSource { Key = "magic" }, new FakeSource { Key = "pokemon", Fail = true } },
            NullLogger<CatalogBulkSync>.Instance);

        var ok = await sync.RunAsync(new CatalogSyncOptions());

        ok.Should().Equal("magic");
        var runs = await _db.CatalogSyncRuns.OrderBy(r => r.GameKey).ToListAsync();
        runs.Should().HaveCount(2);
        runs[0].Should().Match<CatalogSyncRun>(r => r.GameKey == "magic" && r.Succeeded && r.Cards == 10 && r.PricesChanged == 2 && r.FinishedAt != null);
        runs[1].Should().Match<CatalogSyncRun>(r => r.GameKey == "pokemon" && !r.Succeeded && r.Error == "non risponde");

        var status = await sync.StatusAsync();
        status.Single(s => s.GameKey == "magic").LastSuccessAt.Should().NotBeNull();
        status.Single(s => s.GameKey == "pokemon").Should().Match<CatalogSyncStatus>(s => s.LastSuccessAt == null && s.LastRunFailed);

        // Solo i giochi indicati
        await sync.RunAsync(new CatalogSyncOptions { Games = new[] { "magic" } });
        (await _db.CatalogSyncRuns.CountAsync()).Should().Be(3);
    }

    [Fact]
    public async Task MissingGames_AreThoseWithoutASuccessfulRun()
    {
        var sources = new[] { "magic", "onepiece", "lorcana" }.Select(k =>
        {
            var m = new Mock<IBulkCatalogSource>();
            m.Setup(x => x.Key).Returns(k);
            return m.Object;
        }).ToList();
        _db.CatalogSyncRuns.AddRange(
            new CatalogSyncRun { GameKey = "magic", StartedAt = DateTime.UtcNow, FinishedAt = DateTime.UtcNow, Succeeded = true, Cards = 10 },
            new CatalogSyncRun { GameKey = "onepiece", StartedAt = DateTime.UtcNow, FinishedAt = DateTime.UtcNow, Succeeded = false });
        await _db.SaveChangesAsync();

        var sync = new CatalogBulkSync(_db, sources, NullLogger<CatalogBulkSync>.Instance);

        (await sync.MissingGamesAsync()).Should().BeEquivalentTo("onepiece", "lorcana");
    }

    [Fact]
    public async Task ErrorSaysWhoRefused()
    {
        var response = new HttpResponseMessage(HttpStatusCode.Forbidden)
        {
            ReasonPhrase = "Forbidden",
            Content = new StringContent("<html><body><h1>Access denied</h1> Error 1020</body></html>")
        };
        response.Headers.Server.ParseAdd("cloudflare");
        response.Headers.Add("cf-ray", "abc123");

        var act = () => BulkCatalogSource.EnsureSuccessAsync(response, "https://db.ygoprodeck.com/api/v7/cardinfo.php", CancellationToken.None);

        var ex = await act.Should().ThrowAsync<HttpRequestException>();
        ex.Which.Message.Should().Contain("403").And.Contain("db.ygoprodeck.com").And.Contain("cloudflare")
            .And.Contain("Cloudflare").And.Contain("Access denied Error 1020");
        ex.Which.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }
}
