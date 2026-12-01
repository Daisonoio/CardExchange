using System.Text.Json;
using CardExchange.API.Configuration;
using CardExchange.API.Controllers;
using CardExchange.API.DTOs.Requests;
using CardExchange.API.DTOs.Responses;
using CardExchange.API.Services;
using CardExchange.API.Services.Auth;
using CardExchange.API.Services.Email;
using CardExchange.Core.Entities;
using CardExchange.Core.Interfaces;
using CardExchange.Infrastructure.Data;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;

namespace CardExchange.Tests.Controllers;

/// <summary>Accesso con Google: account esistente, primo accesso con iscrizione, controlli su email ed età.</summary>
public class GoogleLoginTests : IDisposable
{
    private readonly ApplicationDbContext _db = new(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
    private readonly Mock<IUserRepository> _users = new();
    private readonly Mock<IGoogleTokenValidator> _google = new();
    private readonly AuthController _controller;

    public GoogleLoginTests()
    {
        var tokens = new Mock<ITokenService>();
        tokens.Setup(t => t.GenerateAccessToken(It.IsAny<User>())).Returns("access");
        tokens.Setup(t => t.GenerateRefreshToken()).Returns("refresh");
        // Il repository usa lo stesso database del test
        _users.Setup(u => u.UsernameExistsAsync(It.IsAny<string>())).ReturnsAsync((string n) => _db.Users.Any(x => x.Username == n));
        _users.Setup(u => u.CreateAsync(It.IsAny<User>())).Callback((User u) => _db.Users.Add(u)).ReturnsAsync((User u) => u);
        _users.Setup(u => u.SaveChangesAsync()).Returns(async () => await _db.SaveChangesAsync() >= 0);
        _controller = new AuthController(_users.Object, tokens.Object,
            Options.Create(new JwtSettings { SecretKey = "TestSecretKeyForUnitTesting123456!@#", Issuer = "i", Audience = "a", AccessTokenExpirationMinutes = 60, RefreshTokenExpirationDays = 7 }),
            _db, new Mock<IEmailSender>().Object, Options.Create(new EmailSettings()), new Mock<INotificationService>().Object, new Mock<ILogger<AuthController>>().Object);
    }

    public void Dispose() => _db.Dispose();

    private void GoogleSays(string sub, string email, bool verified = true) =>
        _google.Setup(g => g.ValidateAsync("tok", It.IsAny<CancellationToken>())).ReturnsAsync(new GoogleIdentity(sub, email, verified, "Mario", "Rossi", null));

    private static JsonElement Json(IActionResult r) => JsonSerializer.SerializeToElement(((ObjectResult)r).Value);

    [Fact]
    public async Task InvalidToken_IsRefused()
    {
        (await _controller.GoogleLogin(new GoogleLoginRequest { Credential = "bad" }, _google.Object)).Should().BeOfType<UnauthorizedObjectResult>();
    }

    [Fact]
    public async Task NewUser_IsAskedToCompleteRegistration_WithASuggestedUsername()
    {
        _db.Users.Add(new User { Email = "altro@t.it", Username = "mario.rossi", PasswordHash = "x" });
        await _db.SaveChangesAsync();
        GoogleSays("g-1", "mario.rossi@gmail.com");

        var body = Json(await _controller.GoogleLogin(new GoogleLoginRequest { Credential = "tok" }, _google.Object));
        body.GetProperty("needsRegistration").GetBoolean().Should().BeTrue();
        body.GetProperty("suggestedUsername").GetString().Should().Be("mario.rossi2");
    }

    [Fact]
    public async Task ExistingAccount_WithTheSameVerifiedEmail_IsLinkedAndLoggedIn()
    {
        var user = new User { Email = "mario@gmail.com", Username = "mario", PasswordHash = "x", IsActive = true };
        _db.Users.Add(user);
        await _db.SaveChangesAsync();
        GoogleSays("g-2", "Mario@gmail.com");

        var result = await _controller.GoogleLogin(new GoogleLoginRequest { Credential = "tok" }, _google.Object);
        ((LoginResponse)((OkObjectResult)result).Value!).AccessToken.Should().Be("access");
        (await _db.Users.FindAsync(user.Id))!.GoogleSubject.Should().Be("g-2");
        user.EmailConfirmed.Should().BeTrue();
    }

    [Fact]
    public async Task UnverifiedGoogleEmail_DoesNotTakeOverAnExistingAccount()
    {
        _db.Users.Add(new User { Email = "mario@gmail.com", Username = "mario", PasswordHash = "x", IsActive = true });
        await _db.SaveChangesAsync();
        GoogleSays("g-3", "mario@gmail.com", verified: false);

        Json(await _controller.GoogleLogin(new GoogleLoginRequest { Credential = "tok" }, _google.Object))
            .GetProperty("needsRegistration").GetBoolean().Should().BeTrue();
    }

    [Fact]
    public async Task Register_NeedsTermsAndMinimumAge_ThenCreatesTheAccountLinkedToGoogle()
    {
        GoogleSays("g-4", "luca@gmail.com");
        var young = DateOnly.FromDateTime(DateTime.UtcNow).AddYears(-12);
        var adult = DateOnly.FromDateTime(DateTime.UtcNow).AddYears(-20);

        (await _controller.GoogleRegister(new GoogleRegisterRequest { Credential = "tok", Username = "luca", BirthDate = adult, AcceptTerms = false }, _google.Object))
            .Should().BeOfType<BadRequestObjectResult>();
        Json(await _controller.GoogleRegister(new GoogleRegisterRequest { Credential = "tok", Username = "luca", BirthDate = young, AcceptTerms = true }, _google.Object))
            .GetProperty("code").GetString().Should().Be("UNDERAGE");

        var ok = await _controller.GoogleRegister(new GoogleRegisterRequest { Credential = "tok", Username = "luca", BirthDate = adult, AcceptTerms = true }, _google.Object);
        ok.Should().BeOfType<OkObjectResult>();
        var user = await _db.Users.SingleAsync(u => u.Username == "luca");
        (user.GoogleSubject, user.Email, user.EmailConfirmed, user.FirstName).Should().Be(("g-4", "luca@gmail.com", true, "Mario"));

        // Secondo accesso: entra direttamente
        (await _controller.GoogleLogin(new GoogleLoginRequest { Credential = "tok" }, _google.Object)).Should().BeOfType<OkObjectResult>()
            .Which.Value.Should().BeOfType<LoginResponse>();
    }
}
