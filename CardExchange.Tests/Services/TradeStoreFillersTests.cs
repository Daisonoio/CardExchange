using CardExchange.API.Services.Entitlements;
using CardExchange.API.Services.Moderation;
using CardExchange.API.Services.Stores;
using CardExchange.API.Services.Trades;
using CardExchange.API.Services;
using CardExchange.Core.Entities;
using CardExchange.Core.Rules;
using CardExchange.Infrastructure.Data;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Moq;

namespace CardExchange.Tests.Services;

/// <summary>"Completa lo scambio": carte dei negozi vicini che l'altro cerca, per chi offre meno.</summary>
public class TradeStoreFillersTests : IDisposable
{
    private readonly ApplicationDbContext _db = new(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
    private readonly HashSet<int> _blocked = new();
    private readonly TradeStoreFillers _fillers;
    private readonly User _mario, _luca, _owner;
    private readonly Store _store;
    private readonly CardInfo _wanted, _other;
    private readonly DateTime _now = DateTime.UtcNow;

    public TradeStoreFillersTests()
    {
        var adult = DateOnly.FromDateTime(DateTime.UtcNow).AddYears(-30);
        User U(string n, ProfileType p = ProfileType.Collector) => new()
        {
            Email = $"{n}@t.it", Username = n, PasswordHash = "x", BirthDate = adult, ProfileType = p,
            Location = new UserLocation { City = "Milano", Province = "MI", Country = "IT", Latitude = 45.46m, Longitude = 9.19m }
        };
        _mario = U("mario");
        _luca = U("luca");
        _owner = U("negozio", ProfileType.Store);
        _db.Users.AddRange(_mario, _luca, _owner);
        var set = new CardSet { Name = "Set", Code = "SET", Game = new Game { Name = "Magic" } };
        _wanted = new CardInfo { Name = "Sol Ring", CardSet = set, ExternalId = "a" };
        _other = new CardInfo { Name = "Island", CardSet = set, ExternalId = "b" };
        _db.CardInfos.AddRange(_wanted, _other);
        _store = new Store { Owner = _owner, Name = "Games Corner", Address = "Via Torino 12", City = "Milano", Latitude = 45.465m, Longitude = 9.19m, Status = StoreStatus.Verified };
        _db.Stores.Add(_store);
        _db.SaveChanges();
        _db.WishlistItems.Add(new WishlistItem { UserId = _luca.Id, CardInfoId = _wanted.Id, Priority = 1 });
        _db.SaveChanges();

        var entitlements = new EntitlementService(_db, new MemoryCache(new MemoryCacheOptions()));
        var blocks = new Mock<IUserBlockService>();
        blocks.Setup(b => b.GetBlockedUserIdsAsync(It.IsAny<int>())).ReturnsAsync(() => _blocked);
        blocks.Setup(b => b.IsBlockedAsync(It.IsAny<int>(), It.IsAny<int>())).ReturnsAsync(false);
        var reservations = new ReservationService(_db, new Mock<INotificationService>().Object, blocks.Object, new Mock<ILogger<ReservationService>>().Object, entitlements);
        _fillers = new TradeStoreFillers(_db, entitlements, blocks.Object, reservations);
    }

    public void Dispose() => _db.Dispose();

    private Card StoreCard(CardInfo info, decimal price, int qty = 1)
    {
        var c = new Card { UserId = _owner.Id, CardInfoId = info.Id, Quantity = qty, IsAvailableForTrade = true, AskingPrice = price, CreatedAt = _now.AddDays(-1) };
        _db.Cards.Add(c);
        _db.SaveChanges();
        return c;
    }

    [Fact]
    public async Task SuggestsWhatTheOtherWants_AtANearbyStore()
    {
        var solRing = StoreCard(_wanted, 9m);
        StoreCard(_other, 9m);   // non in wishlist: non va proposta

        var result = await _fillers.SuggestAsync(_mario.Id, _luca.Id, 10m, Array.Empty<int>(), _now);

        result.Should().ContainSingle();
        result[0].CardId.Should().Be(solRing.Id);
        result[0].StoreName.Should().Be("Games Corner");
        result[0].DistanceKm.Should().Be(1);
    }

    [Fact]
    public async Task TheStore_MustBeConvenientForBoth()
    {
        StoreCard(_wanted, 9m);
        // Luca vive a Torino: il negozio di Milano è comodo per Mario ma non per lui
        var luca = await _db.UserLocations.SingleAsync(l => l.UserId == _luca.Id);
        luca.Latitude = 45.0703m;
        luca.Longitude = 7.6869m;
        await _db.SaveChangesAsync();
        (await _fillers.SuggestAsync(_mario.Id, _luca.Id, 10m, Array.Empty<int>(), _now)).Should().BeEmpty();

        // Luca a Monza (~15 km): va bene per entrambi
        luca.Latitude = 45.5845m;
        luca.Longitude = 9.2744m;
        await _db.SaveChangesAsync();
        (await _fillers.SuggestAsync(_mario.Id, _luca.Id, 10m, Array.Empty<int>(), _now)).Should().ContainSingle();
    }

    [Fact]
    public async Task NothingForMinors_TowardMerchants_OrWithoutAGap()
    {
        StoreCard(_wanted, 9m);
        (await _fillers.SuggestAsync(_mario.Id, _luca.Id, 0m, Array.Empty<int>(), _now)).Should().BeEmpty();

        _luca.ProfileType = ProfileType.Seller;   // chi riceve è un commerciante
        _db.SaveChanges();
        (await _fillers.SuggestAsync(_mario.Id, _luca.Id, 10m, Array.Empty<int>(), _now)).Should().BeEmpty();

        _luca.ProfileType = ProfileType.Collector;
        _mario.BirthDate = DateOnly.FromDateTime(DateTime.UtcNow).AddYears(-15);   // chi propone è minorenne
        _db.SaveChanges();
        (await _fillers.SuggestAsync(_mario.Id, _luca.Id, 10m, Array.Empty<int>(), _now)).Should().BeEmpty();
    }

    [Fact]
    public async Task BuildItems_KeepsTheStorePrice_AndRefusesCardsNoLongerThere()
    {
        var card = StoreCard(_wanted, 9m);
        var (items, error) = await _fillers.BuildItemsAsync(_mario.Id, _luca.Id, new[] { card.Id }, _now);
        error.Should().BeNull();
        items!.Single().Should().Match<TradeOfferStoreItem>(i => i.StoreId == _store.Id && i.CardId == card.Id && i.PriceEur == 9m);

        card.ReservedQuantity = 1;   // presa da qualcun altro
        _db.SaveChanges();
        (await _fillers.BuildItemsAsync(_mario.Id, _luca.Id, new[] { card.Id }, _now)).Error.Should().Contain("non è più disponibile");

        var privateCard = new Card { UserId = _luca.Id, CardInfoId = _wanted.Id, Quantity = 1, IsAvailableForTrade = true };
        _db.Cards.Add(privateCard);
        _db.SaveChanges();
        (await _fillers.BuildItemsAsync(_mario.Id, _luca.Id, new[] { privateCard.Id }, _now)).Error.Should().NotBeNull("solo carte di negozi");
    }

    [Fact]
    public void Rank_HomeStoreFirst_ThenClosestToTheGap_TooExpensiveOut()
    {
        var ranked = StoreFillRules.Rank(new[]
        {
            new StoreFillRules.Candidate(1, 10, 9.5m, 2, false, 1),
            new StoreFillRules.Candidate(2, 11, 6m, 5, true, 2),     // negozio di casa
            new StoreFillRules.Candidate(1, 12, 30m, 1, false, 1),   // più del doppio della differenza
            new StoreFillRules.Candidate(3, 13, 12m, 40, false, 1),  // troppo lontano
        }, 10m);
        ranked.Select(r => r.CardId).Should().Equal(11, 10);
    }
}
