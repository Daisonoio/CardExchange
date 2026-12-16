using CardExchange.API.Services;
using CardExchange.API.Services.Entitlements;
using CardExchange.API.Services.Moderation;
using CardExchange.API.Services.Stores;
using CardExchange.Core.Entities;
using CardExchange.Core.Rules;
using CardExchange.Infrastructure.Data;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Moq;

namespace CardExchange.Tests.Services;

/// <summary>Regole pure dei tavoli da gioco.</summary>
public class TableBookingRulesTests
{
    private static readonly DateTime Now = new(2026, 12, 16, 10, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void AutoAccept_AfterOneHour_OrAtTheStart_IfSooner()
    {
        TableBookingRules.AutoAcceptAt(Now, Now.AddHours(5)).Should().Be(Now.AddHours(1));
        TableBookingRules.AutoAcceptAt(Now, Now.AddMinutes(20)).Should().Be(Now.AddMinutes(20));
        TableBookingRules.EffectiveStatus(TableSeatStatus.Pending, Now, Now.AddHours(5), Now.AddMinutes(59)).Should().Be(TableSeatStatus.Pending);
        TableBookingRules.EffectiveStatus(TableSeatStatus.Pending, Now, Now.AddHours(5), Now.AddHours(1)).Should().Be(TableSeatStatus.Accepted);
        TableBookingRules.EffectiveStatus(TableSeatStatus.Rejected, Now, Now.AddHours(5), Now.AddHours(3)).Should().Be(TableSeatStatus.Rejected);
    }

    [Fact]
    public void FreeSeats_CountPendingAndAcceptedRequests()
    {
        TableBookingRules.FreeSeats(4, 3, 0).Should().Be(1);
        TableBookingRules.FreeSeats(4, 3, 1).Should().Be(0);
        TableBookingRules.FreeSeats(4, 3, 5).Should().Be(0);
    }

    [Fact]
    public void Times_QuarterHours_WithinLimits()
    {
        TableBookingRules.ValidateTimes(Now.AddHours(2), Now.AddHours(5), Now).Should().BeNull();
        TableBookingRules.ValidateTimes(Now.AddHours(2).AddMinutes(10), Now.AddHours(5), Now).Should().NotBeNull();
        TableBookingRules.ValidateTimes(Now.AddHours(-2), Now.AddHours(1), Now).Should().NotBeNull();
        TableBookingRules.ValidateTimes(Now.AddDays(15), Now.AddDays(15).AddHours(2), Now).Should().NotBeNull();
        TableBookingRules.ValidateTimes(Now.AddHours(1), Now.AddHours(1).AddMinutes(15), Now).Should().NotBeNull();
        TableBookingRules.ValidateTimes(Now.AddHours(1), Now.AddHours(8), Now).Should().NotBeNull();
    }

    [Fact]
    public void MinorHours_Between9And20_ItalianTime()
    {
        var italy = TimeZones.Italy;
        DateTime Local(int h, int m = 0) => TimeZoneInfo.ConvertTimeToUtc(new DateTime(2026, 12, 19, h, m, 0, DateTimeKind.Unspecified), italy);
        TableBookingRules.WithinMinorHours(Local(15), Local(18), italy, 9, 20).Should().BeTrue();
        TableBookingRules.WithinMinorHours(Local(17), Local(20), italy, 9, 20).Should().BeTrue();
        TableBookingRules.WithinMinorHours(Local(18), Local(21), italy, 9, 20).Should().BeFalse();
        TableBookingRules.WithinMinorHours(Local(8, 30), Local(10), italy, 9, 20).Should().BeFalse();
    }

    [Fact]
    public void Format_NoContactsOrLinks()
    {
        TableBookingRules.CleanFormat("  Commander  ", out var e1).Should().Be("Commander");
        e1.Should().BeNull();
        TableBookingRules.CleanFormat("scrivimi al 333 1234567", out var e2).Should().BeNull();
        e2.Should().NotBeNull();
        TableBookingRules.CleanFormat("www.esempio.it", out var e3).Should().BeNull();
        e3.Should().NotBeNull();
        TableBookingRules.CleanFormat(null, out var e4).Should().BeNull();
        e4.Should().BeNull();
    }
}

/// <summary>Base comune: un negozio verificato con titolare, due collezionisti adulti e un minorenne.</summary>
public abstract class StoreFeatureTestBase : IDisposable
{
    protected readonly ApplicationDbContext Db = new(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
    protected readonly Mock<INotificationService> Notifications = new();
    protected readonly Mock<IUserBlockService> Blocks = new();
    protected readonly User Owner, Mario, Luca, Teen;
    protected readonly Store Store;
    protected readonly CardInfo SolRing;
    protected HashSet<int> Blocked = new();

    protected StoreFeatureTestBase()
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        User U(string n, DateOnly? birth, ProfileType p = ProfileType.Collector) => new()
        {
            Email = $"{n}@t.it", Username = n, PasswordHash = "x", BirthDate = birth, ProfileType = p
        };
        Owner = U("negozio", today.AddYears(-40), ProfileType.Store);
        Mario = U("mario", today.AddYears(-30));
        Luca = U("luca", today.AddYears(-25));
        Teen = U("teen", today.AddYears(-15));
        Db.Users.AddRange(Owner, Mario, Luca, Teen);
        var set = new CardSet { Name = "Set", Code = "SET", Game = new Game { Name = "Magic" } };
        SolRing = new CardInfo { Name = "Sol Ring", CardSet = set, ExternalId = "a" };
        Db.CardInfos.Add(SolRing);
        Store = new Store { Owner = Owner, Name = "Games Corner", Address = "Via Torino 12", City = "Milano", Latitude = 45.465m, Longitude = 9.19m, Status = StoreStatus.Verified };
        Db.Stores.Add(Store);
        Db.SaveChanges();
        Blocks.Setup(b => b.GetBlockedUserIdsAsync(It.IsAny<int>())).ReturnsAsync(() => Blocked);
    }

    public void Dispose() => Db.Dispose();

    protected void VerifyNotified(int userId, NotificationType type, Times times) =>
        Notifications.Verify(n => n.SendAsync(userId, type, It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<int?>(), It.IsAny<string?>()), times);
}

public class StoreCardRequestServiceTests : StoreFeatureTestBase
{
    private readonly StoreCardRequestService _service;
    private readonly DateTime _now = DateTime.UtcNow;

    public StoreCardRequestServiceTests() =>
        _service = new StoreCardRequestService(Db, Notifications.Object, new Mock<ILogger<StoreCardRequestService>>().Object);

    private void OwnerAddsCard(bool available = true, int qty = 1, int reserved = 0)
    {
        Db.Cards.Add(new Card { UserId = Owner.Id, CardInfoId = SolRing.Id, Quantity = qty, ReservedQuantity = reserved, IsAvailableForTrade = available });
        Db.SaveChanges();
    }

    [Fact]
    public async Task Request_IsIdempotent_AndRefusedIfAlreadyAvailable()
    {
        var a = await _service.CreateAsync(Store.Id, Mario.Id, SolRing.Id, _now);
        var b = await _service.CreateAsync(Store.Id, Mario.Id, SolRing.Id, _now);
        b.Id.Should().Be(a.Id);

        OwnerAddsCard();
        var act = () => _service.CreateAsync(Store.Id, Luca.Id, SolRing.Id, _now);
        await act.Should().ThrowAsync<StoreCardRequestException>();
    }

    [Fact]
    public async Task AnyPrintingOfTheSameCard_SatisfiesTheRequest()
    {
        var reprint = new CardInfo { Name = "Sol Ring", CardSetId = SolRing.CardSetId, ExternalId = "reprint" };
        Db.CardInfos.Add(reprint);
        Db.SaveChanges();
        await _service.CreateAsync(Store.Id, Mario.Id, SolRing.Id, _now);
        // Stessa carta, altra edizione: è la stessa richiesta
        (await _service.CreateAsync(Store.Id, Mario.Id, reprint.Id, _now)).CardInfoId.Should().Be(SolRing.Id);

        Db.Cards.Add(new Card { UserId = Owner.Id, CardInfoId = reprint.Id, Quantity = 1, IsAvailableForTrade = true });
        Db.SaveChanges();
        (await _service.SweepAsync(_now)).Should().Be(1);
        var already = () => _service.CreateAsync(Store.Id, Luca.Id, SolRing.Id, _now);
        await already.Should().ThrowAsync<StoreCardRequestException>();
    }

    [Fact]
    public async Task OwnerCannotRequestFromOwnStore()
    {
        var act = () => _service.CreateAsync(Store.Id, Owner.Id, SolRing.Id, _now);
        await act.Should().ThrowAsync<StoreCardRequestException>();
    }

    [Fact]
    public async Task Sweep_NotifiesOnce_WhenTheCardBecomesAvailable()
    {
        await _service.CreateAsync(Store.Id, Mario.Id, SolRing.Id, _now);
        (await _service.SweepAsync(_now)).Should().Be(0);

        // Copie tutte prenotate o non disponibili allo scambio: non conta
        OwnerAddsCard(available: false);
        OwnerAddsCard(qty: 1, reserved: 1);
        (await _service.SweepAsync(_now)).Should().Be(0);

        OwnerAddsCard();
        (await _service.SweepAsync(_now)).Should().Be(1);
        (await _service.SweepAsync(_now)).Should().Be(0);
        VerifyNotified(Mario.Id, NotificationType.CardArrived, Times.Once());
        (await _service.MineAsync(Mario.Id, Store.Id, _now)).Should().BeEmpty();
    }

    [Fact]
    public async Task Demand_ShowsOnlyCardsWithAtLeastThreePeople_AndTellsTheOwnerOnce()
    {
        await _service.CreateAsync(Store.Id, Mario.Id, SolRing.Id, _now);
        await _service.CreateAsync(Store.Id, Luca.Id, SolRing.Id, _now);
        var (cards, total, hidden) = await _service.DemandAsync(Store.Id, _now);
        cards.Should().BeEmpty();
        total.Should().Be(0);
        hidden.Should().Be(1);
        VerifyNotified(Owner.Id, NotificationType.StoreActivity, Times.Never());

        await _service.CreateAsync(Store.Id, Teen.Id, SolRing.Id, _now);
        (cards, total, hidden) = await _service.DemandAsync(Store.Id, _now);
        cards.Should().ContainSingle().Which.People.Should().Be(3);
        total.Should().Be(3);
        hidden.Should().Be(0);
        VerifyNotified(Owner.Id, NotificationType.StoreActivity, Times.Once());
    }

    [Fact]
    public async Task Cancelled_And_Expired_RequestsDoNotCount()
    {
        var r = await _service.CreateAsync(Store.Id, Mario.Id, SolRing.Id, _now);
        await _service.CancelAsync(r.Id, Mario.Id, _now);
        (await _service.MineAsync(Mario.Id, Store.Id, _now)).Should().BeEmpty();

        await _service.CreateAsync(Store.Id, Luca.Id, SolRing.Id, _now);
        (await _service.MineAsync(Luca.Id, Store.Id, _now + StoreCardRequestService.Validity + TimeSpan.FromDays(1))).Should().BeEmpty();
    }
}

public class PlayTableServiceTests : StoreFeatureTestBase
{
    private readonly PlayTableService _service;
    // Il database imposta CreatedAt con l'orologio reale: i test usano l'ora attuale e un giorno fra tre giorni
    private readonly DateTime _now = DateTime.UtcNow;
    private readonly DateOnly _day = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, TimeZones.Italy)).AddDays(3);
    private readonly int _tableId, _bigTableId;

    public PlayTableServiceTests()
    {
        var entitlements = new EntitlementService(Db, new MemoryCache(new MemoryCacheOptions()));
        _service = new PlayTableService(Db, entitlements, Blocks.Object, Notifications.Object, new Mock<ILogger<PlayTableService>>().Object);
        var tables = _service.SaveTablesAsync(Store.Id, Owner.Id, new[] { new TableInput(null, null, 4), new TableInput(null, "Tavolo grande", 6) }, _now).GetAwaiter().GetResult();
        _tableId = tables[0].Id;
        _bigTableId = tables[1].Id;
    }

    private Task<TableBooking> Book(User host, int startHour = 15, int party = 3, int minutes = 180, bool open = true, int? table = null) =>
        _service.CreateBookingAsync(Store.Id, host.Id, new BookingInput(table ?? _tableId, _day, new TimeOnly(startHour, 0), minutes, null, "Commander", party, open), _now);

    [Fact]
    public async Task OwnerSavesTables_WithDefaultNames()
    {
        var tables = await _service.TablesAsync(Store.Id);
        tables.Select(t => t.Name).Should().Equal("Tavolo 1", "Tavolo grande");
        tables.Select(t => t.Seats).Should().Equal(4, 6);
        var act = () => _service.SaveTablesAsync(Store.Id, Mario.Id, new[] { new TableInput(null, null, 4) }, _now);
        await act.Should().ThrowAsync<PlayTableException>();
    }

    [Fact]
    public async Task SameTable_CannotBeBookedTwiceAtTheSameTime()
    {
        await Book(Mario);
        var act = () => Book(Luca, startHour: 17);
        await act.Should().ThrowAsync<PlayTableException>().WithMessage("*già prenotato*");
        await Book(Luca, startHour: 18);
    }

    [Fact]
    public async Task Join_ThenTableIsFull_AndHostDecides()
    {
        var b = await Book(Mario, party: 3);
        var seat = await _service.JoinAsync(b.Id, Luca.Id, _now);
        VerifyNotified(Mario.Id, NotificationType.PlayTables, Times.Once());

        var day = await _service.DayAsync(Store.Id, _day, Luca.Id, _now);
        var view = day.Tables[0].Bookings.Single();
        view.FreeSeats.Should().Be(0);
        view.MySeatStatus.Should().Be("Pending");
        view.HostUsername.Should().BeNull();   // chi ha prenotato si vede solo una volta accettati
        view.Seats.Should().BeNull();

        var other = await Db.Users.AddAsync(new User { Email = "x@t.it", Username = "x", PasswordHash = "x", BirthDate = DateOnly.FromDateTime(_now).AddYears(-30) });
        await Db.SaveChangesAsync();
        var full = () => _service.JoinAsync(b.Id, other.Entity.Id, _now);
        await full.Should().ThrowAsync<PlayTableException>().WithMessage("*completo*");

        await _service.DecideAsync(seat.Id, Mario.Id, accept: true, _now.AddMinutes(10));
        VerifyNotified(Luca.Id, NotificationType.PlayTables, Times.Once());
        view = (await _service.DayAsync(Store.Id, _day, Luca.Id, _now)).Tables[0].Bookings.Single();
        view.MySeatStatus.Should().Be("Accepted");
        view.HostUsername.Should().Be("mario");

        var hostView = (await _service.DayAsync(Store.Id, _day, Mario.Id, _now)).Tables[0].Bookings.Single();
        hostView.Seats.Should().ContainSingle().Which.Username.Should().Be("luca");
    }

    [Fact]
    public async Task WithoutReply_RequestIsAcceptedAfterOneHour()
    {
        var b = await Book(Mario, party: 2);
        var seat = await _service.JoinAsync(b.Id, Luca.Id, _now);
        (await _service.FinalizeAutoAcceptedAsync(_now.AddMinutes(59))).Should().Be(0);
        (await _service.FinalizeAutoAcceptedAsync(_now.AddHours(1).AddSeconds(5))).Should().Be(1);
        (await Db.TableBookingSeats.FindAsync(seat.Id))!.AutoAccepted.Should().BeTrue();

        var late = () => _service.DecideAsync(seat.Id, Mario.Id, accept: false, _now.AddHours(2));
        await late.Should().ThrowAsync<PlayTableException>();
    }

    [Fact]
    public async Task Minor_CanJoinOnlyBetween9And20()
    {
        var evening = await Book(Mario, startHour: 19, party: 2, minutes: 120, table: _bigTableId);
        var act = () => _service.JoinAsync(evening.Id, Teen.Id, _now);
        await act.Should().ThrowAsync<PlayTableException>().WithMessage("*tra le 9*");

        var afternoon = await Book(Luca, startHour: 15, party: 2);
        await _service.JoinAsync(afternoon.Id, Teen.Id, _now);

        var lateBooking = () => Book(Teen, startHour: 19, party: 2, table: _bigTableId);
        await lateBooking.Should().ThrowAsync<PlayTableException>();
    }

    [Fact]
    public async Task Blocked_UsersCannotJoin_WithAGenericReason()
    {
        var b = await Book(Mario, party: 2);
        Blocked = new HashSet<int> { Mario.Id };
        var act = () => _service.JoinAsync(b.Id, Luca.Id, _now);
        await act.Should().ThrowAsync<PlayTableException>().WithMessage("Non puoi unirti a questo tavolo");
    }

    [Fact]
    public async Task ClosedTable_And_BusyPlayer()
    {
        var closed = await Book(Mario, party: 2, open: false);
        var act = () => _service.JoinAsync(closed.Id, Luca.Id, _now);
        await act.Should().ThrowAsync<PlayTableException>();

        var busy = () => Book(Mario, startHour: 16, table: _bigTableId);
        await busy.Should().ThrowAsync<PlayTableException>().WithMessage("*già un tavolo*");
    }

    [Fact]
    public async Task StoreCancels_EveryoneIsNotified_AndTableCanBeRemovedAfterwards()
    {
        var b = await Book(Mario, party: 2);
        await _service.JoinAsync(b.Id, Luca.Id, _now);
        var remove = () => _service.SaveTablesAsync(Store.Id, Owner.Id, new[] { new TableInput(_bigTableId, "Tavolo grande", 6) }, _now);
        await remove.Should().ThrowAsync<PlayTableException>().WithMessage("*prenotazioni in programma*");

        await _service.CancelBookingAsync(b.Id, Owner.Id, _now);
        (await Db.TableBookings.FindAsync(b.Id))!.Status.Should().Be(TableBookingStatus.CancelledByStore);
        VerifyNotified(Luca.Id, NotificationType.PlayTables, Times.Once());
        // Chi ha prenotato: avviso della richiesta di unirsi e dell'annullamento da parte del negozio
        VerifyNotified(Mario.Id, NotificationType.PlayTables, Times.Exactly(2));
        await remove();
        (await _service.TablesAsync(Store.Id)).Should().ContainSingle();
    }

    [Fact]
    public async Task Leave_FreesTheSeat()
    {
        var b = await Book(Mario, party: 3);
        await _service.JoinAsync(b.Id, Luca.Id, _now);
        await _service.LeaveAsync(b.Id, Luca.Id, _now);
        (await _service.DayAsync(Store.Id, _day, Teen.Id, _now)).Tables[0].Bookings.Single().FreeSeats.Should().Be(1);
    }
}

public class StoreShowcaseServiceTests : StoreFeatureTestBase
{
    private readonly StoreShowcaseService _service;
    private readonly DateTime _now = DateTime.UtcNow;

    public StoreShowcaseServiceTests()
    {
        var entitlements = new EntitlementService(Db, new MemoryCache(new MemoryCacheOptions()));
        var reservations = new ReservationService(Db, Notifications.Object, Blocks.Object, new Mock<ILogger<ReservationService>>().Object, entitlements);
        _service = new StoreShowcaseService(Db, entitlements, reservations);
    }

    private Card OwnerCard(string name, bool available = true)
    {
        var info = new CardInfo { Name = name, CardSetId = SolRing.CardSetId, ExternalId = name };
        var card = new Card { UserId = Owner.Id, CardInfo = info, Quantity = 1, IsAvailableForTrade = available };
        Db.Cards.Add(card);
        Db.SaveChanges();
        return card;
    }

    [Fact]
    public async Task Save_Validates_OwnerSlugAndLimit()
    {
        var c = OwnerCard("Sol Ring");
        var notOwner = () => _service.SaveAsync(Store.Id, Mario.Id, "games-corner", "Games Corner", null, new[] { c.Id });
        await notOwner.Should().ThrowAsync<ShowcaseException>();
        var reserved = () => _service.SaveAsync(Store.Id, Owner.Id, "embed", "Games Corner", null, new[] { c.Id });
        await reserved.Should().ThrowAsync<ShowcaseException>();
        var tooMany = () => _service.SaveAsync(Store.Id, Owner.Id, "games-corner", "Games Corner", null, Enumerable.Range(1, 21).ToList());
        await tooMany.Should().ThrowAsync<ShowcaseException>().WithMessage("*20*");

        // Carte di altri utenti scartate
        var other = new Card { UserId = Mario.Id, CardInfoId = SolRing.Id, Quantity = 1, IsAvailableForTrade = true };
        Db.Cards.Add(other);
        Db.SaveChanges();
        var s = await _service.SaveAsync(Store.Id, Owner.Id, "games-corner", "Games Corner", null, new[] { c.Id, other.Id });
        StoreShowcaseService.ParseIds(s.FeaturedCardIds).Should().Equal(c.Id);
    }

    [Fact]
    public async Task Public_ShowsChosenAvailableCardsInOrder_OrLatestWhenNoneLeft()
    {
        var a = OwnerCard("Alpha");
        var b = OwnerCard("Beta");
        var sold = OwnerCard("Gamma", available: false);
        await _service.SaveAsync(Store.Id, Owner.Id, "games-corner", "Games Corner", null, new[] { b.Id, sold.Id, a.Id });

        var view = (await _service.PublicAsync("games-corner", _now))!.Value.View;
        view.Kind.Should().Be("store");
        view.ShowsLatest.Should().BeFalse();
        view.Cards.Select(x => x.Name).Should().Equal("Beta", "Alpha");

        a.IsAvailableForTrade = false; b.IsAvailableForTrade = false;
        OwnerCard("Delta");
        Db.SaveChanges();
        view = (await _service.PublicAsync("games-corner", _now))!.Value.View;
        view.ShowsLatest.Should().BeTrue();
        view.Cards.Select(x => x.Name).Should().Equal("Delta");

        (await _service.PublicAsync("non-esiste", _now)).Should().BeNull();
    }

    [Fact]
    public async Task Stats_CountViewsAndClicks_PeopleOnlyFromThree()
    {
        var a = OwnerCard("Alpha");
        var s = await _service.SaveAsync(Store.Id, Owner.Id, "games-corner", "Games Corner", null, new[] { a.Id });
        await _service.RecordAsync(s.Id, view: true, click: false, _now);
        await _service.RecordAsync(s.Id, view: true, click: true, _now);
        foreach (var u in new[] { Mario, Luca })
            Db.StoreAttributions.Add(new StoreAttribution { UserId = u.Id, StoreId = Store.Id, Source = AttributionSource.Showcase });
        Db.SaveChanges();

        var stats = await _service.StatsAsync(Store.Id, Owner.Id, _now);
        stats.Views.Should().Be(2);
        stats.ReserveClicks.Should().Be(1);
        stats.Signups.Should().BeNull();

        Db.StoreAttributions.Add(new StoreAttribution { UserId = Teen.Id, StoreId = Store.Id, Source = AttributionSource.Showcase });
        Db.SaveChanges();
        (await _service.StatsAsync(Store.Id, Owner.Id, _now)).Signups.Should().Be(3);
    }
}
