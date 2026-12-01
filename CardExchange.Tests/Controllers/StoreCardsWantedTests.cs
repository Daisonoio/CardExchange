using System.Security.Claims;
using System.Text.Json;
using CardExchange.API.Controllers;
using CardExchange.API.Services;
using CardExchange.API.Services.Entitlements;
using CardExchange.API.Services.Moderation;
using CardExchange.API.Services.Stores;
using CardExchange.Core.Entities;
using CardExchange.Infrastructure.Data;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;

namespace CardExchange.Tests.Controllers;

/// <summary>Nella scheda del negozio: le sue carte che sono nella mia wishlist.</summary>
public class StoreCardsWantedTests : IDisposable
{
    private readonly ApplicationDbContext _db = new(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
    private readonly User _owner, _mario;
    private readonly Store _store;
    private readonly CardInfo _solRing, _island;

    public StoreCardsWantedTests()
    {
        _owner = new User { Email = "o@t.it", Username = "negozio", PasswordHash = "x" };
        _mario = new User { Email = "m@t.it", Username = "mario", PasswordHash = "x" };
        _db.Users.AddRange(_owner, _mario);
        var set = new CardSet { Name = "Set", Code = "S", Game = new Game { Name = "Magic" } };
        _solRing = new CardInfo { Name = "Sol Ring", CardSet = set };
        _island = new CardInfo { Name = "Island", CardSet = set };
        _db.CardInfos.AddRange(_solRing, _island);
        _store = new Store { Owner = _owner, Name = "Games Corner", Address = "Via Roma 1", City = "Milano", Status = StoreStatus.Verified };
        _db.Stores.Add(_store);
        _db.SaveChanges();
        _db.Cards.AddRange(
            new Card { UserId = _owner.Id, CardInfoId = _solRing.Id, Quantity = 2, IsAvailableForTrade = true, Condition = CardCondition.NearMint, CreatedAt = DateTime.UtcNow.AddDays(-2) },
            new Card { UserId = _owner.Id, CardInfoId = _island.Id, Quantity = 5, IsAvailableForTrade = true, CreatedAt = DateTime.UtcNow.AddDays(-2) });
        _db.WishlistItems.Add(new WishlistItem { UserId = _mario.Id, CardInfoId = _solRing.Id, Priority = 1 });
        _db.SaveChanges();
    }

    public void Dispose() => _db.Dispose();

    private ReservationsController As(int userId)
    {
        var entitlements = new EntitlementService(_db, new MemoryCache(new MemoryCacheOptions()));
        var services = new ServiceCollection().AddSingleton<IEntitlementService>(entitlements).BuildServiceProvider();
        var reservations = new ReservationService(_db, new Mock<INotificationService>().Object, new Mock<IUserBlockService>().Object, new Mock<ILogger<ReservationService>>().Object, entitlements);
        var claims = userId == 0 ? Array.Empty<Claim>() : new[] { new Claim(ClaimTypes.NameIdentifier, userId.ToString()) };
        return new ReservationsController(_db, reservations)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { RequestServices = services, User = new ClaimsPrincipal(new ClaimsIdentity(claims, "test")) } }
        };
    }

    private static JsonElement Json(IActionResult r) => JsonSerializer.SerializeToElement(((ObjectResult)r).Value);

    [Fact]
    public async Task CountsAndMarks_TheCardsInMyWishlist()
    {
        var all = Json(await As(_mario.Id).StoreCards(_store.Id, null, null));
        all.GetProperty("allCount").GetInt32().Should().Be(2);
        all.GetProperty("wantedCount").GetInt32().Should().Be(1);
        all.GetProperty("items").EnumerateArray().Single(i => i.GetProperty("name").GetString() == "Sol Ring")
            .GetProperty("inMyWishlist").GetBoolean().Should().BeTrue();

        var wanted = Json(await As(_mario.Id).StoreCards(_store.Id, null, null, wanted: true));
        wanted.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("name").GetString()).Should().Equal("Sol Ring");
    }

    [Fact]
    public async Task WishlistPreferences_AreRespected_AndAnonymousSeeNoMatches()
    {
        var wish = await _db.WishlistItems.SingleAsync();
        wish.PreferredCondition = CardCondition.Mint;   // vuole solo Mint: la copia Near Mint del negozio non basta
        await _db.SaveChangesAsync();
        Json(await As(_mario.Id).StoreCards(_store.Id, null, null)).GetProperty("wantedCount").GetInt32().Should().Be(0);

        Json(await As(0).StoreCards(_store.Id, null, null)).GetProperty("wantedCount").GetInt32().Should().Be(0);
    }
}
