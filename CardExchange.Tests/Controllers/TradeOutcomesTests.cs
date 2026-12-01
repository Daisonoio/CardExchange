using System.Security.Claims;
using System.Text.Json;
using CardExchange.API.Controllers;
using CardExchange.API.Services;
using CardExchange.Core.Entities;
using CardExchange.Core.Rules;
using CardExchange.Infrastructure.Data;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Moq;

namespace CardExchange.Tests.Controllers;

/// <summary>Dopo 48 ore si chiede a chi ha accettato uno scambio se è avvenuto.</summary>
public class TradeOutcomesTests : IDisposable
{
    private readonly ApplicationDbContext _db = new(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
    private readonly Mock<INotificationService> _notifications = new();
    private readonly User _mario, _luca;

    public TradeOutcomesTests()
    {
        _mario = new User { Email = "m@t.it", Username = "mario", PasswordHash = "x" };
        _luca = new User { Email = "l@t.it", Username = "luca", PasswordHash = "x" };
        _db.Users.AddRange(_mario, _luca);
        _db.SaveChanges();
    }

    public void Dispose() => _db.Dispose();

    private TradeOffer Accepted(TimeSpan ago)
    {
        var o = new TradeOffer { SenderId = _mario.Id, ReceiverId = _luca.Id, Status = TradeOfferStatus.Accepted, ResponseDate = DateTime.UtcNow - ago };
        _db.TradeOffers.Add(o);
        _db.SaveChanges();
        return o;
    }

    private TradeOutcomesController As(User u) =>
        new(_db, _notifications.Object, new Mock<ILogger<TradeOutcomesController>>().Object)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, u.Id.ToString()) }, "test")) } }
        };

    private static List<int> Ids(IActionResult r) =>
        JsonSerializer.SerializeToElement(((OkObjectResult)r).Value).EnumerateArray().Select(e => e.GetProperty("tradeOfferId").GetInt32()).ToList();

    [Fact]
    public async Task AsksAfter48Hours_OldestFirst_OnlyWhoHasNotConfirmed()
    {
        var recent = Accepted(TimeSpan.FromHours(20));
        var old = Accepted(TimeSpan.FromDays(5));
        var older = Accepted(TimeSpan.FromDays(9));
        older.SenderConfirmedAt = DateTime.UtcNow;   // Mario ha già confermato quello
        _db.SaveChanges();

        Ids(await As(_mario).AwaitingOutcome()).Should().Equal(old.Id);
        Ids(await As(_luca).AwaitingOutcome()).Should().Equal(older.Id, old.Id);
        recent.Should().NotBeNull();
    }

    [Fact]
    public async Task WithALaterMeetup_AsksTwoHoursAfterIt()
    {
        var offer = Accepted(TimeSpan.FromDays(3));
        _db.TradeMeetups.Add(new TradeMeetup { TradeOfferId = offer.Id, ProposedById = _mario.Id, LocationName = "Negozio", Status = MeetupStatus.Accepted, ScheduledAt = DateTime.UtcNow.AddHours(-1) });
        _db.SaveChanges();
        Ids(await As(_mario).AwaitingOutcome()).Should().BeEmpty("l'incontro è finito da meno di 2 ore");
    }

    [Fact]
    public async Task NotCompleted_ClosesTheTrade_WithTheReason_AndShowsInStats()
    {
        var offer = Accepted(TimeSpan.FromDays(3));
        offer.ReceiverConfirmedAt = DateTime.UtcNow;   // Luca dice che è avvenuto
        _db.SaveChanges();

        (await As(_mario).NotCompleted(offer.Id, new("Other", "boh"))).Should().BeOfType<BadRequestObjectResult>("per 'Altro' serve una spiegazione");
        (await As(_mario).NotCompleted(offer.Id, new("OtherNoShow", null))).Should().BeOfType<OkObjectResult>();

        (await _db.TradeOffers.FindAsync(offer.Id))!.Status.Should().Be(TradeOfferStatus.NotCompleted);
        var report = await _db.TradeOutcomeReports.SingleAsync();
        report.Reason.Should().Be(TradeFailureReason.OtherNoShow);
        report.OtherHadConfirmed.Should().BeTrue();
        _notifications.Verify(n => n.SendAsync(_luca.Id, NotificationType.TradeOfferRejected, "Scambio non concluso", It.IsAny<string>(), offer.Id, "TradeOffer"), Times.Once);
        Ids(await As(_luca).AwaitingOutcome()).Should().BeEmpty();

        var done = Accepted(TimeSpan.FromDays(2));
        done.Status = TradeOfferStatus.Completed;
        _db.SaveChanges();
        var stats = JsonSerializer.SerializeToElement(((OkObjectResult)await As(_mario).Stats()).Value);
        stats.GetProperty("accepted").GetInt32().Should().Be(2);
        stats.GetProperty("completed").GetInt32().Should().Be(1);
        stats.GetProperty("notCompleted").GetInt32().Should().Be(1);
        stats.GetProperty("disputed").GetInt32().Should().Be(1);
    }

    [Theory]
    [InlineData(0, null, 48)]
    [InlineData(0, 24, 48)]       // incontro prima delle 48 ore: si aspettano comunque le 48 ore
    [InlineData(0, 70, 72)]       // incontro dopo: 2 ore dopo l'incontro
    public void AskFrom(int acceptedH, int? meetupH, int expectedH)
    {
        var t0 = new DateTime(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc);
        TradeOutcomeRules.AskFrom(t0.AddHours(acceptedH), meetupH.HasValue ? t0.AddHours(meetupH.Value) : null)
            .Should().Be(t0.AddHours(expectedH));
    }
}
