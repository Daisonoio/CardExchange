using System.Security.Claims;
using System.Text.Json;
using CardExchange.API.Controllers;
using CardExchange.Core.Entities;
using CardExchange.Infrastructure.Data;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CardExchange.Tests.Controllers;

/// <summary>Scheda del titolare: cosa c'è da fare oggi e avanzamento della lista di avvio.</summary>
public class StoreDashboardTests : IDisposable
{
    private readonly ApplicationDbContext _db = new(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
    private readonly User _owner, _mario;
    private readonly Store _store;

    public StoreDashboardTests()
    {
        _owner = new User { Email = "o@t.it", Username = "negozio", PasswordHash = "x", ProfileType = ProfileType.Store };
        _mario = new User { Email = "m@t.it", Username = "mario", PasswordHash = "x" };
        _db.Users.AddRange(_owner, _mario);
        _store = new Store { Owner = _owner, Name = "Games Corner", Address = "Via Torino 12", City = "Milano", Status = StoreStatus.Verified, Phone = "02 123", OpeningHours = "Mar-Sab 10-19" };
        _db.Stores.Add(_store);
        _db.SaveChanges();
    }

    public void Dispose() => _db.Dispose();

    private async Task<JsonElement> Dashboard(int userId)
    {
        var controller = new StoreDashboardController(_db)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, userId.ToString()) }, "test")) } }
        };
        var result = await controller.Get(_store.Id);
        result.Should().BeOfType<OkObjectResult>();
        return JsonSerializer.SerializeToElement(((OkObjectResult)result).Value);
    }

    [Fact]
    public async Task OnlyTheOwnerSeesIt()
    {
        var controller = new StoreDashboardController(_db)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, _mario.Id.ToString()) }, "test")) } }
        };
        (await controller.Get(_store.Id)).Should().BeOfType<ForbidResult>();
    }

    [Fact]
    public async Task CountsWhatToDoToday_AndSetupSteps()
    {
        var set = new CardSet { Name = "Set", Code = "S", Game = new Game { Name = "Magic" } };
        var info = new CardInfo { Name = "Sol Ring", CardSet = set };
        var card = new Card { UserId = _owner.Id, CardInfo = info, Quantity = 3, IsAvailableForTrade = true };
        _db.Cards.Add(card);
        _db.SaveChanges();
        var now = DateTime.UtcNow;
        _db.Reservations.AddRange(
            new Reservation { StoreId = _store.Id, CardId = card.Id, UserId = _mario.Id, Status = ReservationStatus.Pending, ExpiresAt = now.AddDays(1), PickupCode = "A" },
            new Reservation { StoreId = _store.Id, CardId = card.Id, UserId = _mario.Id, Status = ReservationStatus.Confirmed, ExpiresAt = now.AddHours(-1), PickupCode = "B" },
            new Reservation { StoreId = _store.Id, CardId = card.Id, UserId = _mario.Id, Status = ReservationStatus.Confirmed, ExpiresAt = now.AddDays(1), PickupCode = "C" });
        _db.PlayTables.Add(new PlayTable { StoreId = _store.Id, Name = "Tavolo 1", Seats = 4 });
        _db.SaveChanges();

        var d = await Dashboard(_owner.Id);
        var today = d.GetProperty("today");
        today.GetProperty("reservationsToConfirm").GetInt32().Should().Be(1);
        today.GetProperty("reservationsToClose").GetInt32().Should().Be(1);
        today.GetProperty("reservationsToPrepare").GetInt32().Should().Be(1);
        var setup = d.GetProperty("setup");
        setup.GetProperty("profileComplete").GetBoolean().Should().BeFalse();   // manca la descrizione
        setup.GetProperty("availableCards").GetInt32().Should().Be(1);
        setup.GetProperty("tables").GetBoolean().Should().BeTrue();
        setup.GetProperty("showcase").GetBoolean().Should().BeFalse();
        setup.GetProperty("traderOffer").GetBoolean().Should().BeFalse();
    }
}
