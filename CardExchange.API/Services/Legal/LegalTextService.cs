using System.Text.Json;
using System.Text.RegularExpressions;
using CardExchange.Core.Entities;
using CardExchange.Core.Rules;
using CardExchange.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace CardExchange.API.Services.Legal
{
    public record LegalDocument(string Key, string Language, string Title, string Body, string Version, DateTime UpdatedAt, bool RequiresAcceptance, bool HasPlaceholders);
    public record LegalDocumentLink(string Key, string Title, int SortOrder);

    /// <summary>
    /// Testi legali dalla tabella LegalTexts: versione pubblicata più recente per chiave e lingua (con ripiego
    /// sull'italiano) e segnaposto {{company.*}} sostituiti con i valori della stessa tabella.
    /// </summary>
    public class LegalTextService
    {
        public const string Terms = "terms";
        private static readonly Regex Placeholder = new(@"\{\{\s*([a-zA-Z0-9._-]+)\s*\}\}", RegexOptions.Compiled);
        private readonly ApplicationDbContext _db;
        private readonly IMemoryCache _cache;

        public LegalTextService(ApplicationDbContext db, IMemoryCache cache)
        {
            _db = db;
            _cache = cache;
        }

        public static string Normalize(string? lang) => lang != null && lang.StartsWith("en", StringComparison.OrdinalIgnoreCase) ? "en" : "it";

        private Task<List<LegalText>> PublishedAsync() =>
            _cache.GetOrCreateAsync("legal-texts", e =>
            {
                e.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5);
                return _db.LegalTexts.AsNoTracking().Where(t => t.IsPublished).ToListAsync();
            })!;

        public void Invalidate() => _cache.Remove("legal-texts");

        private static LegalText? Current(IEnumerable<LegalText> rows, string key, string lang) =>
            rows.Where(r => r.Key == key && r.Language == lang).OrderByDescending(r => r.UpdatedAt).ThenByDescending(r => r.Id).FirstOrDefault()
            ?? rows.Where(r => r.Key == key && r.Language == "it").OrderByDescending(r => r.UpdatedAt).ThenByDescending(r => r.Id).FirstOrDefault();

        public async Task<LegalDocument?> GetAsync(string key, string? language)
        {
            var lang = Normalize(language);
            var rows = await PublishedAsync();
            var row = Current(rows, key, lang);
            if (row == null) return null;
            var body = Resolve(row.Body, rows, lang);
            return new LegalDocument(row.Key, row.Language, row.Title, body, row.Version, row.UpdatedAt, row.RequiresAcceptance,
                body.Contains("[") && body.Contains("da completare"));
        }

        /// <summary>Documenti pubblicati da mostrare nel menu legale e in fondo alle pagine.</summary>
        public async Task<IReadOnlyList<LegalDocumentLink>> ListAsync(string? language)
        {
            var lang = Normalize(language);
            var rows = await PublishedAsync();
            return rows.Where(r => r.Kind == "document" && r.ShowInFooter).Select(r => r.Key).Distinct()
                .Select(k => Current(rows, k, lang)!)
                .OrderBy(r => r.SortOrder).ThenBy(r => r.Title)
                .Select(r => new LegalDocumentLink(r.Key, r.Title, r.SortOrder)).ToList();
        }

        /// <summary>Versione corrente dei termini d'uso: chi ha accettato una versione diversa deve riaccettarli.</summary>
        public async Task<string> CurrentTermsVersionAsync()
        {
            var row = Current(await PublishedAsync(), Terms, "it");
            return row?.Version ?? LegalTerms.CurrentVersion;
        }

        private static string Resolve(string body, IReadOnlyCollection<LegalText> rows, string lang) =>
            Placeholder.Replace(body, m =>
            {
                var value = Current(rows.Where(r => r.Kind == "value"), m.Groups[1].Value, lang);
                return value?.Body ?? m.Value;
            });

        /// <summary>Carica i testi predefiniti (Seed/legal-texts.json) per le chiavi e lingue che mancano. Non sovrascrive mai.</summary>
        public static async Task<int> SeedAsync(ApplicationDbContext db, string path, ILogger logger)
        {
            if (!File.Exists(path)) { logger.LogWarning("Testi legali predefiniti non trovati in {Path}", path); return 0; }
            var defaults = JsonSerializer.Deserialize<List<SeedRow>>(await File.ReadAllTextAsync(path), new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new();
            var existing = (await db.LegalTexts.Select(t => new { t.Key, t.Language }).ToListAsync())
                .Select(x => (x.Key, x.Language)).ToHashSet();
            var added = 0;
            foreach (var d in defaults.Where(d => !existing.Contains((d.Key, d.Language))))
            {
                db.LegalTexts.Add(new LegalText
                {
                    Key = d.Key, Language = d.Language, Kind = d.Kind, Title = d.Title, Body = d.Body, Version = d.Version,
                    IsPublished = true, ShowInFooter = d.ShowInFooter, RequiresAcceptance = d.RequiresAcceptance, SortOrder = d.SortOrder,
                    UpdatedAt = DateTime.UtcNow
                });
                added++;
            }
            if (added > 0) await db.SaveChangesAsync();
            return added;
        }

        private record SeedRow(string Key, string Language, string Kind, string Title, string Body, string Version, bool ShowInFooter, bool RequiresAcceptance, int SortOrder);
    }
}
