using CardExchange.API.Services.Entitlements;
using CardExchange.API.Services.Insights;
using CardExchange.API.Services.Stores;
using CardExchange.Core.Entities;
using CardExchange.Infrastructure.Data;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace CardExchange.Tests.Services;

public class RoleInsightsTests : IDisposable
{
    private readonly ApplicationDbContext _db = new(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
    private readonly RoleInsights _insights;
    private readonly DateTime _now = new(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);

    public RoleInsightsTests() =>
        _insights = new RoleInsights(_db, new EntitlementService(_db, new MemoryCache(new MemoryCacheOptions())), new StoreStatsService(_db));

    public void Dispose() => _db.Dispose();

    private User U(string n, ProfileType p = ProfileType.Collector)
    {
        var u = new User { Email = $"{n}@t.it", Username = n, PasswordHash = "x", ProfileType = p };
        _db.Users.Add(u);
        _db.SaveChanges();
        return u;
    }

    [Fact]
    public async Task SamePageForAll_BaseSectionFirst_ThenOneSectionPerRole()
    {
        var collector = U("mario");
        (await _insights.ComputeAsync(collector.Id, 30, _now)).Select(s => s.Role).Should().Equal("collector");

        var seller = U("banco", ProfileType.Seller);
        (await _insights.ComputeAsync(seller.Id, 30, _now)).Select(s => s.Role).Should().Equal("collector", "seller");

        var owner = U("titolare", ProfileType.Store);
        _db.Stores.Add(new Store { OwnerId = owner.Id, Name = "Games Corner", Address = "Via Roma 1", City = "Milano", Status = StoreStatus.Verified });
        _db.SaveChanges();
        var sections = await _insights.ComputeAsync(owner.Id, 30, _now);
        sections.Select(s => s.Role).Should().Equal("collector", "store");
        sections[1].Title.Should().Be("Games Corner");
    }

    [Fact]
    public async Task PeopleCounts_BelowThree_AreHidden()
    {
        var owner = U("titolare", ProfileType.Store);
        var store = new Store { OwnerId = owner.Id, Name = "Games Corner", Address = "Via Roma 1", City = "Milano", Status = StoreStatus.Verified };
        _db.Stores.Add(store);
        _db.SaveChanges();
        for (var i = 0; i < 2; i++) _db.Users.Add(new User { Email = $"c{i}@t.it", Username = $"c{i}", PasswordHash = "x", HomeStoreId = store.Id });
        _db.SaveChanges();

        var home = (await _insights.ComputeAsync(owner.Id, 30, _now))[1].Metrics.Single(m => m.Key == "homeCustomers");
        home.Value.Should().BeNull();

        _db.Users.Add(new User { Email = "c3@t.it", Username = "c3", PasswordHash = "x", HomeStoreId = store.Id });
        _db.SaveChanges();
        (await _insights.ComputeAsync(owner.Id, 30, _now))[1].Metrics.Single(m => m.Key == "homeCustomers").Value.Should().Be(3);
    }

    [Fact]
    public async Task Collector_CountsCompletedTrades_AndComparesWithThePreviousPeriod()
    {
        var mario = U("mario");
        var luca = U("luca");
        _db.TradeOffers.AddRange(
            new TradeOffer { SenderId = mario.Id, ReceiverId = luca.Id, Status = TradeOfferStatus.Completed, ResponseDate = _now.AddDays(-12), CompletedDate = _now.AddDays(-10) },
            new TradeOffer { SenderId = luca.Id, ReceiverId = mario.Id, Status = TradeOfferStatus.Completed, ResponseDate = _now.AddDays(-42), CompletedDate = _now.AddDays(-40) },
            new TradeOffer { SenderId = mario.Id, ReceiverId = luca.Id, Status = TradeOfferStatus.NotCompleted, ResponseDate = DateTime.UtcNow.AddDays(-5) });
        _db.SaveChanges();

        var section = (await _insights.ComputeAsync(mario.Id, 30, _now)).Single();
        var trades = section.Metrics.Single(m => m.Key == "tradesCompleted");
        (trades.Value, trades.Previous).Should().Be((1m, 1m));
        section.Headline.Key.Should().Be("tradesCompleted");
    }
}
