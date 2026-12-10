using CardExchange.API.Services.Catalog;
using CardExchange.Core.Entities;
using CardExchange.Infrastructure.Data;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace CardExchange.Tests.Services;

/// <summary>Ricerca nel catalogo copiato ogni notte: parole in qualsiasi ordine, punteggiatura ignorata.</summary>
public class LocalCatalogSearchTests : IDisposable
{
    private readonly ApplicationDbContext _db = new(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    public void Dispose() => _db.Dispose();

    private void Seed(string key, bool synced, params CardInfo[] cards)
    {
        var game = new Game { Name = key, CatalogKey = key };
        var set = new CardSet { Game = game, Code = "S1", Name = "Set 1" };
        _db.Add(set);
        foreach (var c in cards) { c.CardSet = set; _db.Add(c); }
        if (synced) _db.CatalogSyncRuns.Add(new CatalogSyncRun { GameKey = key, StartedAt = DateTime.UtcNow, FinishedAt = DateTime.UtcNow, Succeeded = true, Cards = cards.Length });
        _db.SaveChanges();
    }

    [Fact]
    public void Tokens_IgnorePunctuationAndDuplicates()
    {
        LocalCatalogSearch.Tokens("Monkey.D.Luffy  luffy").Should().Equal("Monkey", "D", "Luffy");
        LocalCatalogSearch.Tokens(" - ").Should().BeEmpty();
    }

    [Fact]
    public async Task WordsMatchInAnyOrder_WithoutPunctuation()
    {
        Seed("yugioh", true,
            new CardInfo { Name = "Blue-Eyes White Dragon", CardNumber = "SDK-001" },
            new CardInfo { Name = "Blue-Eyes Jet Dragon", CardNumber = "BACH-EN001" },
            new CardInfo { Name = "Dark Magician", CardNumber = "LOB-005" });

        var page = await new LocalCatalogSearch(_db).SearchAsync("yugioh", "dragon blue eyes", 0, 10);

        page!.Total.Should().Be(2);
        page.Cards.Select(c => c.Name).Should().BeEquivalentTo("Blue-Eyes White Dragon", "Blue-Eyes Jet Dragon");
    }

    [Fact]
    public async Task ExactNameComesFirst()
    {
        Seed("onepiece", true,
            new CardInfo { Name = "Luffy & Ace", OnePieceTcgId = "OP02-001" },
            new CardInfo { Name = "Monkey.D.Luffy (Alternate Art)", OnePieceTcgId = "OP01-024_p1" },
            new CardInfo { Name = "Monkey.D.Luffy", OnePieceTcgId = "OP01-024" });

        var page = await new LocalCatalogSearch(_db).SearchAsync("onepiece", "monkey d luffy", 0, 10);

        page!.Cards.Select(c => c.Name).Should().Equal("Monkey.D.Luffy", "Monkey.D.Luffy (Alternate Art)");
    }

    [Fact]
    public async Task FindsCardByCode()
    {
        Seed("onepiece", true,
            new CardInfo { Name = "Roronoa Zoro", OnePieceTcgId = "OP01-001", CardNumber = "OP01-001" },
            new CardInfo { Name = "Nami", OnePieceTcgId = "OP01-016", CardNumber = "OP01-016" });

        var page = await new LocalCatalogSearch(_db).SearchAsync("onepiece", "OP01-001", 0, 10);

        page!.Cards.Should().ContainSingle().Which.Name.Should().Be("Roronoa Zoro");
    }

    [Fact]
    public async Task FindsYuGiOhCardByAnyPrintCode()
    {
        Seed("yugioh", true,
            new CardInfo { Name = "Blue-Eyes White Dragon", CardNumber = "SDK-001", YuGiOhData = "{\"cardSets\":[{\"setCode\":\"SDK-001\"},{\"setCode\":\"LOB-EN001\"}]}" },
            new CardInfo { Name = "Dark Magician", CardNumber = "LOB-005", YuGiOhData = "{\"cardSets\":[{\"setCode\":\"LOB-005\"}]}" });

        var page = await new LocalCatalogSearch(_db).SearchAsync("yugioh", "lob-en001", 0, 10);

        page!.Cards.Should().ContainSingle().Which.Name.Should().Be("Blue-Eyes White Dragon");
    }

    [Fact]
    public async Task WithoutCompleteSync_ReturnsNull_SoTheExternalSourceIsUsed()
    {
        Seed("lorcana", false, new CardInfo { Name = "Elsa - Snow Queen" });

        (await new LocalCatalogSearch(_db).SearchAsync("lorcana", "elsa", 0, 10)).Should().BeNull();
    }

    [Theory]
    [InlineData("dark arbo", "name:\"dark arbo*\"")]
    [InlineData(" Charizard ex* ", "name:\"Charizard ex*\"")]
    [InlineData("blaine's char", "name:blaine's* name:char*")]
    public void PokemonSearch_MatchesTheBeginningOfTheName(string input, string expected) =>
        CardExchange.API.Controllers.PokemonTcgController.PrefixQuery(input).Should().Be(expected);
}
