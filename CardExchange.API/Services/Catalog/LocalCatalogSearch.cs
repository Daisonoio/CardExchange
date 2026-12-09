using System.Text.RegularExpressions;
using CardExchange.Core.Entities;
using CardExchange.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace CardExchange.API.Services.Catalog
{
    /// <summary>
    /// Ricerca delle carte nel catalogo copiato ogni notte (<see cref="Bulk.CatalogBulkSync"/>), senza chiamare le API esterne.
    /// Si usa solo per i giochi con almeno un recupero completo riuscito: prima il database conteneva solo le carte
    /// già aggiunte da qualcuno e avrebbe nascosto tutte le altre.
    /// Ogni parola della ricerca deve comparire nel nome o nel codice della carta, in qualsiasi ordine: trattini, punti
    /// e apostrofi non contano ("blue eyes" trova "Blue-Eyes White Dragon", "monkey d luffy" trova "Monkey.D.Luffy").
    /// </summary>
    public class LocalCatalogSearch
    {
        private const int MaxTokens = 8;
        private static readonly Regex PrintCode = new(@"^[A-Za-z0-9]{2,5}-[A-Za-z]{0,2}\d{2,4}$", RegexOptions.CultureInvariant);
        private readonly ApplicationDbContext _db;

        public LocalCatalogSearch(ApplicationDbContext db) => _db = db;

        public record Page(int Total, List<CardInfo> Cards);

        /// <summary>Parole della ricerca: solo lettere e cifre, senza ripetizioni.</summary>
        public static List<string> Tokens(string query) =>
            Regex.Split(query ?? string.Empty, @"[^\p{L}\p{N}]+")
                .Where(t => t.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Take(MaxTokens)
                .ToList();

        /// <summary>Null se il catalogo locale del gioco non è completo: allora si usa la fonte esterna.</summary>
        public async Task<Page?> SearchAsync(string gameKey, string query, int skip, int take, CancellationToken ct = default)
        {
            var synced = await _db.CatalogSyncRuns.AsNoTracking()
                .AnyAsync(r => r.GameKey == gameKey && r.Succeeded && r.Cards > 0, ct);
            if (!synced) return null;
            var gameId = await _db.Games.AsNoTracking()
                .Where(g => g.CatalogKey == gameKey).Select(g => (int?)g.Id).FirstOrDefaultAsync(ct);
            if (gameId == null) return null;

            var tokens = Tokens(query);
            if (tokens.Count == 0) return new Page(0, new List<CardInfo>());

            var cards = _db.CardInfos.AsNoTracking().Where(ci => ci.CardSet.GameId == gameId.Value);

            // Codice di stampa Yu-Gi-Oh! (es. LOB-EN001): la carta può averlo in una qualsiasi delle sue ristampe
            var trimmed = query.Trim();
            if (PrintCode.IsMatch(trimmed))
            {
                var code = $"%\"setCode\":\"{trimmed.ToUpperInvariant()}\"%";
                var byCode = cards.Where(ci => ci.YuGiOhData != null && EF.Functions.Like(ci.YuGiOhData, code));
                var found = await byCode.OrderBy(ci => ci.Name).Include(ci => ci.CardSet).Skip(skip).Take(take).ToListAsync(ct);
                if (found.Count > 0) return new Page(await byCode.CountAsync(ct), found);
            }

            foreach (var token in tokens)
            {
                var pattern = $"%{token}%";
                cards = cards.Where(ci => EF.Functions.Like(ci.Name, pattern)
                    || (ci.CardNumber != null && EF.Functions.Like(ci.CardNumber, pattern))
                    || (ci.OnePieceTcgId != null && EF.Functions.Like(ci.OnePieceTcgId, pattern)));
            }

            var total = await cards.CountAsync(ct);
            // Prima il nome identico, poi quelli che iniziano con la ricerca, poi i nomi più corti
            var phrase = query.Trim().Replace("%", "").Replace("_", "");
            var page = await cards
                .OrderBy(ci => EF.Functions.Like(ci.Name, phrase) ? 0 : EF.Functions.Like(ci.Name, phrase + "%") ? 1 : 2)
                .ThenBy(ci => ci.Name.Length)
                .ThenBy(ci => ci.Name)
                .ThenBy(ci => ci.Id)
                .Skip(skip).Take(take)
                .Include(ci => ci.CardSet)
                .ToListAsync(ct);
            return new Page(total, page);
        }
    }
}
