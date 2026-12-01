using System.Security.Claims;
using CardExchange.API.Controllers;
using CardExchange.API.Services;
using CardExchange.API.Services.Stores;
using CardExchange.Core.Entities;
using CardExchange.Core.Rules;
using CardExchange.Infrastructure.Data;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Moq;

namespace CardExchange.Tests.Services;

/// <summary>"Sono arrivato" all'incontro e offerta del negozio per chi scambia lì.</summary>
public class StoreArrivalAndOfferTests : IDisposable
{
    private readonly ApplicationDbContext _db = new(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
    private readonly User _mario, _luca, _owner;
    private readonly Store _store;
    private readonly TradeOffer _offer;
    private readonly TradeMeetup _meetup;
    private readonly DateTime _now = DateTime.UtcNow;

    public StoreArrivalAndOfferTests()
    {
        _mario = new User { Email = "m@t.it", Username = "mario", PasswordHash = "x" };
        _luca = new User { Email = "l@t.it", Username = "luca", PasswordHash = "x" };
        _owner = new User { Email = "o@t.it", Username = "negozio", PasswordHash = "x" };
        _db.Users.AddRange(_mario, _luca, _owner);
        _store = new Store { Owner = _owner, Name = "Games Corner", Address = "Via Torino 12", City = "Milano", Latitude = 45.4600m, Longitude = 9.1840m, Status = StoreStatus.Verified };
        _db.Stores.Add(_store);
        _offer = new TradeOffer { Sender = _mario, Receiver = _luca, Status = TradeOfferStatus.Accepted, ResponseDate = _now.AddDays(-1) };
        _db.TradeOffers.Add(_offer);
        _db.SaveChanges();
        _meetup = new TradeMeetup
        {
            TradeOfferId = _offer.Id, ProposedById = _luca.Id, Store = _store, LocationName = "Games Corner",
            Latitude = 45.4600m, Longitude = 9.1840m, ScheduledAt = _now.AddMinutes(10), Status = MeetupStatus.Accepted
        };
        _db.TradeMeetups.Add(_meetup);
        _db.SaveChanges();
    }

    public void Dispose() => _db.Dispose();

    private static ControllerContext As(User u) => new()
    {
        HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, u.Id.ToString()) }, "test")) }
    };

    private MeetupsController Meetups(User u) =>
        new(_db, new Mock<INotificationService>().Object, new Mock<ILogger<MeetupsController>>().Object) { ControllerContext = As(u) };

    private static MeetupsController.ArrivedRequest At(double lat, double lon, double? accuracy = 20) => new() { Latitude = lat, Longitude = lon, Accuracy = accuracy };

    // ---------------- Sono arrivato ----------------

    [Fact]
    public void Window_AndDistance()
    {
        MeetupArrival.IsOpen(_now, _now.AddMinutes(-61)).Should().BeFalse();
        MeetupArrival.IsOpen(_now, _now.AddMinutes(-59)).Should().BeTrue();
        MeetupArrival.IsOpen(_now, _now.AddHours(3).AddMinutes(1)).Should().BeFalse();
        MeetupArrival.IsNear(45.4600m, 9.1840m, 45.4610, 9.1840, 20).Should().BeTrue();   // ~110 m
        MeetupArrival.IsNear(45.4600m, 9.1840m, 45.4650, 9.1840, 20).Should().BeFalse();  // ~550 m
    }

    [Fact]
    public async Task Arrived_Near_SavesOnlyTheOutcome_AndTheOtherSeesIt()
    {
        var result = await Meetups(_mario).Arrived(_offer.Id, _meetup.Id, At(45.4605, 9.1843));
        var dto = (MeetupsController.MeetupDto)((OkObjectResult)result.Result!).Value!;
        dto.MeArrived.Should().BeTrue();
        dto.OtherArrived.Should().BeFalse();
        _meetup.SenderArrivedAt.Should().NotBeNull();
        _meetup.ReceiverArrivedAt.Should().BeNull();

        var forLuca = await Meetups(_luca).List(_offer.Id);
        var lucaView = ((IEnumerable<MeetupsController.MeetupDto>)((OkObjectResult)forLuca.Result!).Value!).Single();
        lucaView.OtherArrived.Should().BeTrue();
        lucaView.MeArrived.Should().BeFalse();
        lucaView.CanCheckIn.Should().BeTrue();
    }

    [Fact]
    public async Task Arrived_TooFar_OrOutsideTheWindow_OrNotConfirmed_IsRefused()
    {
        (await Meetups(_mario).Arrived(_offer.Id, _meetup.Id, At(45.47, 9.19))).Result.Should().BeOfType<BadRequestObjectResult>();
        (await Meetups(_mario).Arrived(_offer.Id, _meetup.Id, At(45.4600, 9.1840, accuracy: 2000))).Result.Should().BeOfType<BadRequestObjectResult>();
        _meetup.ScheduledAt = _now.AddHours(5);
        _db.SaveChanges();
        (await Meetups(_mario).Arrived(_offer.Id, _meetup.Id, At(45.4600, 9.1840))).Result.Should().BeOfType<BadRequestObjectResult>();
        _meetup.ScheduledAt = _now;
        _meetup.Status = MeetupStatus.Proposed;
        _db.SaveChanges();
        (await Meetups(_mario).Arrived(_offer.Id, _meetup.Id, At(45.4600, 9.1840))).Result.Should().BeOfType<BadRequestObjectResult>();
        _meetup.SenderArrivedAt.Should().BeNull();
    }

    [Fact]
    public void BothArrived_OutcomeIsAskedTwoHoursAfterTheMeetup_NotAfter48Hours()
    {
        var accepted = _now;
        var meetup = _now.AddHours(3);
        TradeOutcomeRules.AskFrom(accepted, meetup, bothArrived: true).Should().Be(meetup + TradeOutcomeRules.AfterMeetup);
        TradeOutcomeRules.AskFrom(accepted, meetup, bothArrived: false).Should().Be(accepted + TradeOutcomeRules.AfterAcceptance);
    }

    // ---------------- Offerta per chi scambia da te ----------------

    [Fact]
    public async Task Offer_GivesOnePersonalCodePerParticipant_OnlyWhenActive()
    {
        var svc = new TraderOfferService(_db);
        (await svc.ForMeetupAsync(_meetup.Id, _mario.Id, _now)).Should().BeNull("il negozio non ha un'offerta attiva");

        await svc.Invoking(s => s.SetAsync(_store.Id, _mario.Id, "-10%", true)).Should().ThrowAsync<UnauthorizedAccessException>();
        await svc.Invoking(s => s.SetAsync(_store.Id, _owner.Id, "  ", true)).Should().ThrowAsync<TraderOfferException>();
        await svc.SetAsync(_store.Id, _owner.Id, "-10% sulle buste", true);

        var mario = await svc.ForMeetupAsync(_meetup.Id, _mario.Id, _now);
        mario!.Text.Should().Be("-10% sulle buste");
        mario.Code.Should().HaveLength(6);
        (await svc.ForMeetupAsync(_meetup.Id, _mario.Id, _now))!.Code.Should().Be(mario.Code, "il codice resta lo stesso");
        var luca = await svc.ForMeetupAsync(_meetup.Id, _luca.Id, _now);
        luca!.Code.Should().NotBe(mario.Code);
        (await svc.ForMeetupAsync(_meetup.Id, _owner.Id, _now)).Should().BeNull("solo chi partecipa all'incontro");

        // Incontro non confermato: nessun codice nuovo
        _meetup.Status = MeetupStatus.Proposed;
        _db.SaveChanges();
        _db.TraderOfferCodes.RemoveRange(_db.TraderOfferCodes);
        _db.SaveChanges();
        (await svc.ForMeetupAsync(_meetup.Id, _mario.Id, _now)).Should().BeNull();
    }

    [Fact]
    public async Task Redeem_OnceOnly_ByTheStoreOwner_BeforeExpiry()
    {
        var svc = new TraderOfferService(_db);
        await svc.SetAsync(_store.Id, _owner.Id, "-10% sulle buste", true);
        var code = (await svc.ForMeetupAsync(_meetup.Id, _mario.Id, _now))!.Code;

        await svc.Invoking(s => s.RedeemAsync(_store.Id, _mario.Id, code, null, _now)).Should().ThrowAsync<UnauthorizedAccessException>();
        await svc.Invoking(s => s.RedeemAsync(_store.Id, _owner.Id, "ZZZZZZ", null, _now)).Should().ThrowAsync<TraderOfferException>();
        await svc.Invoking(s => s.RedeemAsync(_store.Id, _owner.Id, code, null, _now.AddDays(10))).Should().ThrowAsync<TraderOfferException>().WithMessage("Codice scaduto");

        var row = await svc.RedeemAsync(_store.Id, _owner.Id, code.ToLowerInvariant(), 23.456m, _now);
        row.AmountEur.Should().Be(23.46m);
        row.UserId.Should().Be(_mario.Id);
        await svc.Invoking(s => s.RedeemAsync(_store.Id, _owner.Id, code, null, _now)).Should().ThrowAsync<TraderOfferException>().WithMessage("Codice già usato");
        (await svc.ForMeetupAsync(_meetup.Id, _mario.Id, _now))!.Redeemed.Should().BeTrue();
    }
}
