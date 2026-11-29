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
using Microsoft.Extensions.DependencyInjection;
using Moq;

namespace CardExchange.Tests.Controllers;

/// <summary>Commerciante con "Sono qui" attivo: la sua bancarella è il punto d'incontro consigliato.</summary>
public class MeetupStallTests : IDisposable
{
    private readonly ApplicationDbContext _db = new(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
    private readonly User _seller, _buyer;
    private readonly TradeOffer _offer;
    private readonly DateTime _now = DateTime.UtcNow;

    public MeetupStallTests()
    {
        var adult = DateOnly.FromDateTime(DateTime.UtcNow).AddYears(-30);
        User U(string n, ProfileType p, double lat, double lon) => new()
        {
            Email = $"{n}@t.it", Username = n, PasswordHash = "x", BirthDate = adult, ProfileType = p,
            Location = new UserLocation { City = "Milano", Province = "MI", Country = "IT", Latitude = (decimal)lat, Longitude = (decimal)lon }
        };
        _seller = U("banco", ProfileType.Seller, 45.46, 9.19);
        _buyer = U("mario", ProfileType.Collector, 45.48, 9.22);
        var owner = U("titolare", ProfileType.Store, 45.47, 9.20);
        _db.Users.AddRange(_seller, _buyer, owner);
        _db.Stores.Add(new Store { Owner = owner, Name = "Games Corner", Address = "Via Torino 12", City = "Milano", Latitude = 45.465m, Longitude = 9.19m, Status = StoreStatus.Verified, IsSafeMeetupSpot = true });
        _offer = new TradeOffer { Sender = _buyer, Receiver = _seller, Status = TradeOfferStatus.Accepted };
        _db.TradeOffers.Add(_offer);
        _db.SaveChanges();
    }

    public void Dispose() => _db.Dispose();

    private LocationBroadcast LiveStall(TimeSpan? left = null, User? author = null)
    {
        var b = new LocationBroadcast
        {
            AuthorId = (author ?? _seller).Id, PlaceName = "Mercatino di Porta Genova", SpotDetail = "Banco 12",
            Latitude = 45.452m, Longitude = 9.170m, StartsAt = _now.AddHours(-1), EndsAt = _now + (left ?? TimeSpan.FromHours(4))
        };
        _db.LocationBroadcasts.Add(b);
        _db.SaveChanges();
        return b;
    }

    private MeetupsController As(User u) =>
        new(_db, new Mock<INotificationService>().Object, new Mock<ILogger<MeetupsController>>().Object)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { RequestServices = new ServiceCollection().BuildServiceProvider(), User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, u.Id.ToString()) }, "test")) } }
        };

    private async Task<List<MeetupsController.MeetupSpotDto>> SpotsFor(User u) =>
        ((IEnumerable<MeetupsController.MeetupSpotDto>)((OkObjectResult)(await As(u).Suggestions(_offer.Id)).Result!).Value!).ToList();

    [Fact]
    public async Task WithSonoQuiActive_TheStallComesFirst_ThenTheStores()
    {
        var stall = LiveStall();

        var forBuyer = await SpotsFor(_buyer);
        forBuyer[0].Kind.Should().Be("stall");
        forBuyer[0].BroadcastId.Should().Be(stall.Id);
        forBuyer[0].HostUsername.Should().Be("banco");
        forBuyer[0].IsMine.Should().BeFalse();
        forBuyer.Skip(1).Should().OnlyContain(s => s.Kind == "store").And.NotBeEmpty();

        (await SpotsFor(_seller))[0].IsMine.Should().BeTrue();
    }

    [Fact]
    public async Task WithoutSonoQui_OrWhenItIsEndingOrEnded_OnlyStores()
    {
        (await SpotsFor(_buyer)).Should().OnlyContain(s => s.Kind == "store");

        LiveStall(left: TimeSpan.FromMinutes(10));             // chiude prima che si possa fissare l'incontro
        var ended = LiveStall();
        ended.EndedAt = _now.AddMinutes(-5);
        _db.SaveChanges();
        (await SpotsFor(_buyer)).Should().OnlyContain(s => s.Kind == "store");
    }

    [Fact]
    public async Task WithAMinor_NoStall_OnlyPartnerStores()
    {
        LiveStall();
        _buyer.BirthDate = DateOnly.FromDateTime(DateTime.UtcNow).AddYears(-15);
        _db.SaveChanges();
        (await SpotsFor(_seller)).Should().OnlyContain(s => s.Kind == "store");
    }

    [Fact]
    public async Task Propose_AtTheStall_WhileItIsThere()
    {
        var stall = LiveStall();
        var ok = await As(_buyer).Propose(_offer.Id, new MeetupsController.ProposeMeetupRequest
        {
            ScheduledAt = new DateTimeOffset(_now.AddHours(1)), LocationName = "", BroadcastId = stall.Id
        });
        var meetup = (MeetupsController.MeetupDto)((OkObjectResult)ok.Result!).Value!;
        meetup.LocationName.Should().Be("Mercatino di Porta Genova · Banco 12");
        meetup.Latitude.Should().Be(45.452m);

        var late = await As(_buyer).Propose(_offer.Id, new MeetupsController.ProposeMeetupRequest
        {
            ScheduledAt = new DateTimeOffset(_now.AddHours(6)), LocationName = "", BroadcastId = stall.Id
        });
        JsonSerializer.SerializeToElement(((BadRequestObjectResult)late.Result!).Value).GetProperty("message").GetString()
            .Should().StartWith("La bancarella c'è fino alle");
    }

    [Fact]
    public async Task Propose_WithSomeoneElsesStall_IsRefused()
    {
        var stranger = new User { Email = "x@t.it", Username = "altro", PasswordHash = "x", BirthDate = new DateOnly(1990, 1, 1) };
        _db.Users.Add(stranger);
        _db.SaveChanges();
        var notTheirs = LiveStall(author: stranger);
        var result = await As(_buyer).Propose(_offer.Id, new MeetupsController.ProposeMeetupRequest
        {
            ScheduledAt = new DateTimeOffset(_now.AddHours(1)), LocationName = "", BroadcastId = notTheirs.Id
        });
        result.Result.Should().BeOfType<BadRequestObjectResult>();
    }

    [Theory]
    [InlineData(-60, 240, null, true)]
    [InlineData(-60, 20, null, false)]     // chiude tra 20 minuti: troppo presto per fissare
    [InlineData(10, 240, null, false)]     // non ancora iniziato
    [InlineData(-60, 240, -5, false)]      // terminato a mano
    public void StallAvailable(int startMin, int endMin, int? endedMin, bool expected)
    {
        var now = new DateTime(2026, 11, 29, 10, 0, 0, DateTimeKind.Utc);
        MeetupSpots.StallAvailable(now.AddMinutes(startMin), now.AddMinutes(endMin), endedMin.HasValue ? now.AddMinutes(endedMin.Value) : null, now, TimeSpan.FromMinutes(30))
            .Should().Be(expected);
    }
}
