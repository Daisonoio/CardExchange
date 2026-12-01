using CardExchange.API.Services.Legal;
using CardExchange.Core.Entities;
using CardExchange.Infrastructure.Data;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;

namespace CardExchange.Tests.Services;

/// <summary>Testi legali da database: versione corrente, lingua, segnaposto e testi predefiniti.</summary>
public class LegalTextServiceTests : IDisposable
{
    private readonly ApplicationDbContext _db = new(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
    private LegalTextService Service => new(_db, new MemoryCache(new MemoryCacheOptions()));

    public void Dispose() => _db.Dispose();

    private void Add(string key, string lang, string body, string version = "1", string kind = "document", bool published = true, int minutesAgo = 10) =>
        _db.LegalTexts.Add(new LegalText { Key = key, Language = lang, Kind = kind, Title = key, Body = body, Version = version, IsPublished = published, UpdatedAt = DateTime.UtcNow.AddMinutes(-minutesAgo) });

    [Fact]
    public async Task LatestPublishedVersion_WithPlaceholders_AndItalianFallback()
    {
        Add("terms", "it", "Vecchi termini di {{company.name}}", "2026-11", minutesAgo: 60);
        Add("terms", "it", "Nuovi termini di {{company.name}}", "2027-01", minutesAgo: 5);
        Add("terms", "it", "Bozza", "2027-02", published: false, minutesAgo: 1);
        Add("company.name", "it", "Carte Srl", kind: "value");
        await _db.SaveChangesAsync();

        var it = await Service.GetAsync("terms", "it");
        (it!.Body, it.Version).Should().Be(("Nuovi termini di Carte Srl", "2027-01"));
        (await Service.GetAsync("terms", "en-GB"))!.Language.Should().Be("it", "manca l'inglese: si usa l'italiano");
        (await Service.CurrentTermsVersionAsync()).Should().Be("2027-01");
        (await Service.GetAsync("nope", "it")).Should().BeNull();
    }

    [Fact]
    public async Task Defaults_AreLoadedOnce_AndNeverOverwriteEdits()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Seed", "legal-texts.json");
        File.Exists(path).Should().BeTrue("il file dei testi predefiniti va copiato con l'API");

        var added = await LegalTextService.SeedAsync(_db, path, NullLogger.Instance);
        added.Should().BeGreaterThan(20);
        var privacy = await _db.LegalTexts.SingleAsync(t => t.Key == "privacy" && t.Language == "it");
        privacy.Body = "Testo modificato dall'amministrazione";
        await _db.SaveChangesAsync();

        (await LegalTextService.SeedAsync(_db, path, NullLogger.Instance)).Should().Be(0);
        (await _db.LegalTexts.SingleAsync(t => t.Key == "privacy" && t.Language == "it")).Body.Should().Be("Testo modificato dall'amministrazione");

        var docs = await Service.ListAsync("it");
        docs.Select(d => d.Key).Should().Contain(new[] { "privacy", "terms", "cookies", "sales", "dsa", "imprint", "community", "accessibility" });
        (await Service.GetAsync("imprint", "it"))!.HasPlaceholders.Should().BeTrue("i dati del titolare sono ancora da completare");
    }
}
