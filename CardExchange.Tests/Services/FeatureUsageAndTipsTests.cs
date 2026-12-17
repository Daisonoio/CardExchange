using CardExchange.API.Services;
using CardExchange.API.Services.Entitlements;
using CardExchange.API.Services.Metrics;
using CardExchange.API.Services.Stores;
using CardExchange.Core.Entities;
using FluentAssertions;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Moq;

namespace CardExchange.Tests.Services;

public class FeatureUsageTests : StoreFeatureTestBase
{
    [Fact]
    public async Task Uses_AddUpPerPersonAndDay()
    {
        var day = PlanMetrics.ItalianDay(DateTime.UtcNow);
        await FeatureUsageWriter.SaveAsync(Db, new[]
        {
            new FeatureUsageRecorder.Use(day, "cards.add", Mario.Id),
            new FeatureUsageRecorder.Use(day, "cards.add", Mario.Id),
            new FeatureUsageRecorder.Use(day, "cards.add", Luca.Id),
        });
        await FeatureUsageWriter.SaveAsync(Db, new[] { new FeatureUsageRecorder.Use(day, "cards.add", Mario.Id) });

        Db.FeatureUsages.Single(f => f.UserId == Mario.Id).Count.Should().Be(3);
        Db.FeatureUsages.Count().Should().Be(2);
    }

    [Fact]
    public async Task Report_PeopleUses_PreviousPeriod_AndStoresUsingIt()
    {
        var now = DateTime.UtcNow;
        var today = PlanMetrics.ItalianDay(now);
        Db.FeatureUsages.AddRange(
            new FeatureUsage { Day = today, Feature = "cards.add", UserId = Mario.Id, Count = 4 },
            new FeatureUsage { Day = today.AddDays(-3), Feature = "cards.add", UserId = Luca.Id, Count = 1 },
            new FeatureUsage { Day = today.AddDays(-40), Feature = "cards.add", UserId = Teen.Id, Count = 1 },
            new FeatureUsage { Day = today, Feature = "store.showcase.save", UserId = Owner.Id, Count = 2 });
        Db.SaveChanges();

        var rows = await new FeatureUsageReport(Db).BuildAsync(now, 30);
        var cards = rows.Single(r => r.Feature == "cards.add");
        cards.Users.Should().Be(2);
        cards.Uses.Should().Be(5);
        cards.PreviousUsers.Should().Be(1);
        cards.StoresUsing.Should().BeNull();
        var showcase = rows.Single(r => r.Feature == "store.showcase.save");
        showcase.StoresUsing.Should().Be(1);
        showcase.VerifiedStores.Should().Be(1);
        rows.Single(r => r.Feature == "table.join").Users.Should().Be(0);
    }

    [Fact]
    public void UnknownFeatures_AreNotRecorded()
    {
        var recorder = new FeatureUsageRecorder();
        recorder.Record(Mario.Id, "non.esiste", DateTime.UtcNow);
        recorder.Record(0, "cards.add", DateTime.UtcNow);
        recorder.Reader.TryRead(out _).Should().BeFalse();
        recorder.Record(Mario.Id, "cards.add", DateTime.UtcNow);
        recorder.Reader.TryRead(out _).Should().BeTrue();
    }
}

public class StoreTipsTests : StoreFeatureTestBase
{
    private readonly StoreTips _tips;
    private readonly StoreCardRequestService _requests;
    private readonly DateTime _now = DateTime.UtcNow;

    public StoreTipsTests()
    {
        var entitlements = new EntitlementService(Db, new MemoryCache(new MemoryCacheOptions()));
        _requests = new StoreCardRequestService(Db, Notifications.Object, new Mock<ILogger<StoreCardRequestService>>().Object);
        _tips = new StoreTips(Db, entitlements, _requests, Notifications.Object, new Mock<ILogger<StoreTips>>().Object);
    }

    private void OwnerCards(int n)
    {
        for (var i = 0; i < n; i++)
            Db.Cards.Add(new Card { UserId = Owner.Id, CardInfo = new CardInfo { Name = $"Carta {i}", CardSetId = SolRing.CardSetId }, Quantity = 1, IsAvailableForTrade = true });
        Db.SaveChanges();
    }

    [Fact]
    public async Task Showcase_SuggestedWithTenCards_OrAWebsite_UntilItExists()
    {
        OwnerCards(5);
        (await _tips.ForStoreAsync(Store, _now)).Select(t => t.Key).Should().NotContain("showcase").And.Contain("cards");

        OwnerCards(5);
        var tip = (await _tips.ForStoreAsync(Store, _now)).First(t => t.Key == "showcase");
        tip.Body.Should().Contain("10 carte");

        Store.Website = "https://gamescorner.it";
        Db.SaveChanges();
        (await _tips.ForStoreAsync(Store, _now)).First(t => t.Key == "showcase").Title.Should().Contain("sito");

        Db.SellerShowcases.Add(new SellerShowcase { UserId = Owner.Id, StoreId = Store.Id, Slug = "games-corner", DisplayName = "Games Corner" });
        Db.SaveChanges();
        (await _tips.ForStoreAsync(Store, _now)).Select(t => t.Key).Should().NotContain("showcase");
    }

    [Fact]
    public async Task CardRequestedByThree_IsTheFirstTip()
    {
        OwnerCards(12);
        foreach (var u in new[] { Mario, Luca, Teen }) await _requests.CreateAsync(Store.Id, u.Id, SolRing.Id, _now);
        var tips = await _tips.ForStoreAsync(Store, _now);
        tips[0].Key.Should().Be("requests");
        tips[0].Title.Should().Be("3 persone aspettano Sol Ring");
    }

    [Fact]
    public async Task Notifications_AtMostOnceAWeek_NeverTheSameTipWithin30Days()
    {
        OwnerCards(12);
        (await _tips.NotifyAsync(_now)).Should().Be(1);
        (await _tips.NotifyAsync(_now.AddDays(3))).Should().Be(0);          // meno di una settimana
        (await _tips.NotifyAsync(_now.AddDays(8))).Should().Be(1);          // un altro consiglio
        Db.StoreTipsSent.Select(t => t.TipKey).Distinct().Count().Should().Be(2);
        (await _tips.NotifyAsync(_now.AddDays(16))).Should().Be(0);         // non restano consigli nuovi
        VerifyNotified(Owner.Id, NotificationType.StoreActivity, Times.Exactly(2));
    }
}
