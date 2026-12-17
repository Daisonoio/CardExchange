using System.Security.Claims;
using System.Text.Json;
using CardExchange.API.Controllers;
using CardExchange.API.Services;
using CardExchange.API.Services.Moderation;
using CardExchange.Core.Entities;
using CardExchange.Infrastructure.Data;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Moq;

namespace CardExchange.Tests.Controllers;

/// <summary>Home del collezionista: primi passi e consiglio del momento.</summary>
public class GettingStartedTests : IDisposable
{
    private readonly ApplicationDbContext _db = new(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
    private readonly User _mario;
    private readonly CardSet _set;

    public GettingStartedTests()
    {
        _mario = new User
        {
            Email = "m@t.it", Username = "mario", PasswordHash = "x", BirthDate = DateOnly.FromDateTime(DateTime.UtcNow).AddYears(-30),
            Location = new UserLocation { City = "Milano", Country = "IT", Latitude = 45.46m, Longitude = 9.19m, MaxDistanceKm = 30 }
        };
        var owner = new User { Email = "o@t.it", Username = "negozio", PasswordHash = "x", ProfileType = ProfileType.Store };
        _db.Users.AddRange(_mario, owner);
        _db.Stores.Add(new Store { Owner = owner, Name = "Games Corner", Address = "Via Torino 12", City = "Milano", Latitude = 45.465m, Longitude = 9.19m, Status = StoreStatus.Verified });
        _set = new CardSet { Name = "Set", Code = "S", Game = new Game { Name = "Magic" } };
        _db.SaveChanges();
    }

    public void Dispose() => _db.Dispose();

    private async Task<JsonElement> Get()
    {
        var controller = new GettingStartedController(_db)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, _mario.Id.ToString()) }, "test")) } }
        };
        var blocks = new Mock<IUserBlockService>();
        blocks.Setup(b => b.GetBlockedUserIdsAsync(It.IsAny<int>())).ReturnsAsync(new HashSet<int>());
        var result = await controller.Get(new NearbyWishlistMatches(_db, blocks.Object));
        return JsonSerializer.SerializeToElement(((OkObjectResult)result).Value);
    }

    [Fact]
    public async Task NewCollector_StepsToDo_AndHomeStoreTip()
    {
        var d = await Get();
        var steps = d.GetProperty("steps");
        steps.GetProperty("location").GetBoolean().Should().BeTrue();
        steps.GetProperty("wishlist").GetInt32().Should().Be(0);
        steps.GetProperty("homeStore").GetBoolean().Should().BeFalse();
        d.GetProperty("tips").EnumerateArray().Select(t => t.GetProperty("Key").GetString()).Should().Contain("homeStore");
    }

    [Fact]
    public async Task AllCardsOnKeep_SuggestsMakingThemAvailable()
    {
        for (var i = 0; i < 5; i++)
            _db.Cards.Add(new Card { UserId = _mario.Id, CardInfo = new CardInfo { Name = $"Carta {i}", CardSet = _set }, Quantity = 1, IsAvailableForTrade = false });
        _db.SaveChanges();
        var tip = (await Get()).GetProperty("tips").EnumerateArray().First();
        tip.GetProperty("Key").GetString().Should().Be("keepCards");
        tip.GetProperty("Title").GetString().Should().Contain("5 carte");
    }
}
