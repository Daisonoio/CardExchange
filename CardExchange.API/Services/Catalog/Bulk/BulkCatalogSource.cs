using System.Text.Json;
using CardExchange.Core.Entities;
using CardExchange.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace CardExchange.API.Services.Catalog.Bulk
{
    public record BulkSyncResult(int Cards, int Created, int PricesChanged)
    {
        public static BulkSyncResult Empty { get; } = new(0, 0, 0);
        public BulkSyncResult Add(BulkSyncResult other) => new(Cards + other.Cards, Created + other.Created, PricesChanged + other.PricesChanged);
    }

    /// <summary>
    /// Fonte del catalogo completo di un gioco per il recupero notturno: poche richieste (file completi o elenchi
    /// interi), poi tutte le carte e i prezzi nel nostro database. Le ricerche degli utenti non dipendono più
    /// dall'API esterna per le carte già scaricate.
    /// </summary>
    public interface IBulkCatalogSource
    {
        /// <summary>Chiave del gioco (Game.CatalogKey): magic, pokemon, yugioh, onepiece, lorcana.</summary>
        string Key { get; }
        Task<BulkSyncResult> SyncAsync(CancellationToken ct = default);
    }

    public abstract class BulkCatalogSource : IBulkCatalogSource
    {
        /// <summary>Client HTTP con timeout lungo per i file completi (Program.cs).</summary>
        public const string HttpClientName = "catalog-bulk";
        public const int DefaultBatchSize = 1000;

        protected static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

        protected readonly ApplicationDbContext Db;
        protected readonly IHttpClientFactory Http;
        protected readonly ILogger Logger;

        protected BulkCatalogSource(ApplicationDbContext db, IHttpClientFactory http, ILogger logger)
        {
            Db = db;
            Http = http;
            Logger = logger;
        }

        public abstract string Key { get; }
        public int BatchSize { get; set; } = DefaultBatchSize;

        public abstract Task<BulkSyncResult> SyncAsync(CancellationToken ct = default);

        protected HttpClient Client() => Http.CreateClient(HttpClientName);

        protected async Task<T> GetJsonAsync<T>(string url, CancellationToken ct) where T : class
        {
            using var response = await Client().GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
            await EnsureSuccessAsync(response, url, ct);
            await using var stream = await response.Content.ReadAsStreamAsync(ct);
            return await JsonSerializer.DeserializeAsync<T>(stream, JsonOptions, ct)
                   ?? throw new InvalidOperationException($"Risposta vuota da {url}");
        }

        /// <summary>
        /// Come EnsureSuccessStatusCode, ma l'errore dice chi ha risposto: sito, server (es. cloudflare o un proxy
        /// della rete locale) e l'inizio della risposta. Un 403 da più fonti insieme indica di solito un blocco di rete.
        /// </summary>
        public static async Task EnsureSuccessAsync(HttpResponseMessage response, string url, CancellationToken ct)
        {
            if (response.IsSuccessStatusCode) return;
            string body;
            try
            {
                body = await response.Content.ReadAsStringAsync(ct);
            }
            catch (Exception)
            {
                body = string.Empty;
            }
            body = System.Text.RegularExpressions.Regex.Replace(System.Text.RegularExpressions.Regex.Replace(body, "<[^>]+>", " "), @"\s+", " ").Trim();
            if (body.Length > 300) body = body[..300] + "…";
            var server = response.Headers.Server.Count > 0 ? response.Headers.Server.ToString() : "non indicato";
            var hints = new List<string> { $"server: {server}" };
            if (response.Headers.Contains("cf-ray")) hints.Add("protezione Cloudflare del sito");
            if (response.Headers.Contains("Via") || response.Headers.Contains("X-Squid-Error") || response.Headers.Contains("Proxy-Agent"))
                hints.Add("risposta di un proxy della rete");
            throw new HttpRequestException(
                $"{(int)response.StatusCode} ({response.ReasonPhrase}) da {new Uri(url).Host} [{string.Join("; ", hints)}]" + (body.Length > 0 ? $": {body}" : ""),
                null, response.StatusCode);
        }

        protected async Task<int> EnsureGameAsync(string name, string publisher, string description, CancellationToken ct)
        {
            var game = await Db.Games.IgnoreQueryFilters().FirstOrDefaultAsync(g => g.CatalogKey == Key || g.Name == name, ct);
            if (game == null)
            {
                game = new Game { Name = name, Publisher = publisher, Description = description };
                Db.Games.Add(game);
            }
            game.CatalogKey = Key;
            await Db.SaveChangesAsync(ct);
            return game.Id;
        }

        /// <summary>
        /// Crea i set che mancano (per codice) e restituisce codice → id per tutti quelli richiesti.
        /// <paramref name="sets"/>: codice → nome.
        /// </summary>
        protected async Task<Dictionary<string, int>> EnsureSetsByCodeAsync(int gameId, IDictionary<string, string> sets, CancellationToken ct)
        {
            var codes = sets.Keys.ToList();
            var existing = await Db.CardSets.IgnoreQueryFilters().Where(s => s.GameId == gameId && codes.Contains(s.Code))
                .Select(s => new { s.Code, s.Id }).ToListAsync(ct);
            var map = existing.GroupBy(s => s.Code, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First().Id, StringComparer.OrdinalIgnoreCase);
            var added = new List<CardSet>();
            foreach (var (code, name) in sets)
            {
                if (map.ContainsKey(code)) continue;
                var set = new CardSet { GameId = gameId, Code = code, Name = string.IsNullOrWhiteSpace(name) ? code : name };
                Db.CardSets.Add(set);
                added.Add(set);
            }
            if (added.Count > 0)
            {
                await Db.SaveChangesAsync(ct);
                foreach (var s in added) map[s.Code] = s.Id;
            }
            return map;
        }

        /// <summary>
        /// Crea o aggiorna un blocco di carte: una sola query per le esistenti, un solo salvataggio.
        /// Conta le carte nuove e quelle con un prezzo cambiato. Il contesto viene svuotato dopo ogni blocco.
        /// </summary>
        protected async Task<BulkSyncResult> UpsertBatchAsync<T>(
            IReadOnlyList<T> batch,
            Func<T, string> keyOf,
            Func<List<string>, IQueryable<CardInfo>> existingByKeys,
            Func<CardInfo, string?> keyOfInfo,
            Func<T, int> setIdOf,
            Action<T, CardInfo> map,
            CancellationToken ct)
        {
            if (batch.Count == 0) return BulkSyncResult.Empty;
            var keys = batch.Select(keyOf).Where(k => !string.IsNullOrWhiteSpace(k)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            var existing = (await existingByKeys(keys).ToListAsync(ct))
                .Where(ci => keyOfInfo(ci) != null)
                .GroupBy(ci => keyOfInfo(ci)!, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.OrderBy(ci => ci.Id).First(), StringComparer.OrdinalIgnoreCase);

            int created = 0, changed = 0;
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var item in batch)
            {
                var key = keyOf(item);
                if (string.IsNullOrWhiteSpace(key) || !seen.Add(key)) continue;
                if (existing.TryGetValue(key, out var info))
                {
                    var before = Prices(info);
                    map(item, info);
                    if (before != Prices(info)) changed++;
                }
                else
                {
                    info = new CardInfo { CardSetId = setIdOf(item) };
                    map(item, info);
                    Db.CardInfos.Add(info);
                    created++;
                }
            }
            await Db.SaveChangesAsync(ct);
            Db.ChangeTracker.Clear();
            return new BulkSyncResult(seen.Count, created, changed);
        }

        private static (decimal?, decimal?, decimal?, decimal?) Prices(CardInfo ci) => (ci.PriceEur, ci.PriceEurFoil, ci.PriceUsd, ci.PriceUsdFoil);
    }
}
