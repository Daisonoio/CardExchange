using CardExchange.API.Controllers;
using CardExchange.API.Services.Trades;
using CardExchange.Core.Entities;
using CardExchange.Infrastructure.Data;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace CardExchange.Tests.Services;

/// <summary>Luogo e data dell'incontro, decisi già quando si accetta lo scambio.</summary>
public class MeetupPlannerTests : IDisposable
{
    private readonly ApplicationDbContext _db = new(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
    private readonly MeetupPlanner _planner;
    private readonly TradeOffer _offer;
    private readonly Store _store;
    private readonly DateTime _now = DateTime.UtcNow;

    public MeetupPlannerTests()
    {
        _planner = new MeetupPlanner(_db);
        var mario = new User { Email = "m@t.it", Username = "mario", PasswordHash = "x" };
        var luca = new User { Email = "l@t.it", Username = "luca", PasswordHash = "x" };
        var owner = new User { Email = "o@t.it", Username = "negozio", PasswordHash = "x" };
        _db.Users.AddRange(mario, luca, owner);
        _store = new Store { Owner = owner, Name = "Games Corner", Address = "Via Torino 12", City = "Milano", Latitude = 45.46m, Longitude = 9.18m, Status = StoreStatus.Verified };
        _db.Stores.Add(_store);
        _offer = new TradeOffer { Sender = mario, Receiver = luca, Status = TradeOfferStatus.Pending };   // ancora da accettare
        _db.TradeOffers.Add(_offer);
        _db.SaveChanges();
    }

    public void Dispose() => _db.Dispose();

    private MeetupsController.ProposeMeetupRequest At(TimeSpan inFuture, int? storeId = null, string place = "") =>
        new() { ScheduledAt = new DateTimeOffset(_now + inFuture), LocationName = place, StoreId = storeId };

    [Fact]
    public async Task AtAStore_TakesNameAndPositionFromItsPage_EvenBeforeAcceptance()
    {
        var result = await _planner.BuildAsync(_offer, _offer.ReceiverId, At(TimeSpan.FromDays(1), _store.Id), _now, null);
        result.Error.Should().BeNull();
        result.Meetup!.LocationName.Should().Be("Games Corner");
        result.Meetup.Address.Should().Be("Via Torino 12, Milano");
        result.Meetup.StoreId.Should().Be(_store.Id);
        result.Meetup.ProposedById.Should().Be(_offer.ReceiverId);
    }

    [Fact]
    public async Task RefusesTooSoon_TooFar_AndNoPlace()
    {
        (await _planner.BuildAsync(_offer, _offer.ReceiverId, At(TimeSpan.FromMinutes(10), _store.Id), _now, null)).Error.Should().Contain("30 minuti");
        (await _planner.BuildAsync(_offer, _offer.ReceiverId, At(TimeSpan.FromDays(90), _store.Id), _now, null)).Error.Should().Contain("60 giorni");
        (await _planner.BuildAsync(_offer, _offer.ReceiverId, At(TimeSpan.FromDays(1)), _now, null)).Error.Should().Be("Indica il luogo dell'incontro");
        (await _planner.BuildAsync(_offer, _offer.ReceiverId, At(TimeSpan.FromDays(1), place: "Bar Centrale"), _now, null)).Meetup!.LocationName.Should().Be("Bar Centrale");
    }
}

public class MeetupAttentionTests : IDisposable
{
    private readonly ApplicationDbContext _db = new(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
    private readonly User _mario, _luca;
    private readonly TradeOffer _offer;

    public MeetupAttentionTests()
    {
        _mario = new User { Email = "m@t.it", Username = "mario", PasswordHash = "x" };
        _luca = new User { Email = "l@t.it", Username = "luca", PasswordHash = "x" };
        _db.Users.AddRange(_mario, _luca);
        _offer = new TradeOffer { Sender = _mario, Receiver = _luca, Status = TradeOfferStatus.Accepted, ResponseDate = DateTime.UtcNow };
        _db.TradeOffers.Add(_offer);
        _db.SaveChanges();
    }

    public void Dispose() => _db.Dispose();

    private MeetupAttentionController As(User u) => new(_db)
    {
        ControllerContext = new Microsoft.AspNetCore.Mvc.ControllerContext
        {
            HttpContext = new Microsoft.AspNetCore.Http.DefaultHttpContext
            { User = new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity(new[] { new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.NameIdentifier, u.Id.ToString()) }, "test")) }
        }
    };

    private static System.Text.Json.JsonElement Json(Microsoft.AspNetCore.Mvc.IActionResult r) =>
        System.Text.Json.JsonSerializer.SerializeToElement(((Microsoft.AspNetCore.Mvc.ObjectResult)r).Value);

    [Fact]
    public async Task TheProposer_SeesTheAcceptanceWithThePlace_TheOtherSeesTheReminderTheDayBefore()
    {
        // Luca accetta lo scambio di Mario proponendo luogo e data (domani, tra 20 ore)
        _db.TradeMeetups.Add(new TradeMeetup { TradeOfferId = _offer.Id, ProposedById = _luca.Id, LocationName = "Games Corner", ScheduledAt = DateTime.UtcNow.AddHours(20), Status = MeetupStatus.Proposed, CreatedAt = _offer.ResponseDate!.Value });
        _db.SaveChanges();

        var mario = Json(await As(_mario).Get());
        var proposal = mario.GetProperty("toAnswer").EnumerateArray().Single();
        proposal.GetProperty("locationName").GetString().Should().Be("Games Corner");
        proposal.GetProperty("withAcceptance").GetBoolean().Should().BeTrue();
        mario.GetProperty("upcoming").EnumerateArray().Should().BeEmpty("prima deve rispondere alla proposta");

        var luca = Json(await As(_luca).Get());
        luca.GetProperty("toAnswer").EnumerateArray().Should().BeEmpty();
        luca.GetProperty("upcoming").EnumerateArray().Single().GetProperty("proposedByMe").GetBoolean().Should().BeTrue();
    }
}
