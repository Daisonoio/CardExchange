using System.Text.Json;
using System.Text.Json.Serialization;
using CardExchange.API.DTOs.OnePieceTcg;
using CardExchange.API.DTOs.PokemonTcg;
using CardExchange.API.DTOs.Scryfall;
using CardExchange.API.DTOs.YuGiOh;
using CardExchange.API.Services.Import;
using CardExchange.Core.Entities;
using CardExchange.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace CardExchange.API.Services.Catalog.Bulk
{
    // ------------------------------------------------------------------ Magic

    /// <summary>
    /// Magic: il file completo "Default Cards" di Scryfall (una stampa per carta, prezzi compresi), letto a pezzi
    /// senza caricarlo tutto in memoria. È il modo che Scryfall chiede per volumi alti. Esclude le carte solo digitali.
    /// </summary>
    public class MagicBulkSource : BulkCatalogSource
    {
        public const string BulkInfoUrl = "https://api.scryfall.com/bulk-data/default-cards";
        private readonly IScryfallService _scryfall;

        public MagicBulkSource(ApplicationDbContext db, IHttpClientFactory http, IScryfallService scryfall, ILogger<MagicBulkSource> logger)
            : base(db, http, logger) => _scryfall = scryfall;

        public override string Key => "magic";

        private class BulkInfo
        {
            /// <summary>File JSON (un array di carte).</summary>
            [JsonPropertyName("download_uri")] public string? DownloadUri { get; set; }
            /// <summary>File JSON Lines compresso (una carta per riga), il formato attuale di Scryfall.</summary>
            [JsonPropertyName("jsonl_download_uri")] public string? JsonlDownloadUri { get; set; }
        }

        public override async Task<BulkSyncResult> SyncAsync(CancellationToken ct = default)
        {
            var gameId = await EnsureGameAsync(MagicCatalogService.MagicGameName, "Wizards of the Coast", "Il gioco di carte collezionabili più famoso al mondo", ct);
            var setIds = await SyncSetsAsync(gameId, ct);

            var info = await GetJsonAsync<BulkInfo>(BulkInfoUrl, ct);
            var url = info.JsonlDownloadUri ?? info.DownloadUri;
            if (string.IsNullOrEmpty(url)) throw new InvalidOperationException("Scryfall non ha indicato il file completo");

            using var response = await Client().GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
            await EnsureSuccessAsync(response, url, ct);
            await using var stream = await response.Content.ReadAsStreamAsync(ct);

            var total = BulkSyncResult.Empty;
            var batch = new List<ScryfallCard>(BatchSize);
            await foreach (var card in ReadCardsAsync(stream, url, ct))
            {
                if (card == null || card.Digital || string.IsNullOrEmpty(card.Id)) continue;
                batch.Add(card);
                if (batch.Count >= BatchSize)
                {
                    total = total.Add(await FlushAsync(gameId, setIds, batch, ct));
                    batch.Clear();
                }
            }
            return total.Add(await FlushAsync(gameId, setIds, batch, ct));
        }

        /// <summary>Legge le carte una alla volta: JSON Lines (anche compresso .gz) oppure un array JSON.</summary>
        public static async IAsyncEnumerable<ScryfallCard?> ReadCardsAsync(Stream stream, string url,
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct = default)
        {
            var path = new Uri(url).AbsolutePath;
            Stream input = path.EndsWith(".gz", StringComparison.OrdinalIgnoreCase)
                ? new System.IO.Compression.GZipStream(stream, System.IO.Compression.CompressionMode.Decompress)
                : stream;
            if (path.Contains(".jsonl", StringComparison.OrdinalIgnoreCase))
            {
                using var reader = new StreamReader(input);
                while (await reader.ReadLineAsync(ct) is { } line)
                {
                    if (string.IsNullOrWhiteSpace(line)) continue;
                    yield return JsonSerializer.Deserialize<ScryfallCard>(line, JsonOptions);
                }
            }
            else
            {
                await foreach (var card in JsonSerializer.DeserializeAsyncEnumerable<ScryfallCard>(input, JsonOptions, ct))
                    yield return card;
            }
        }

        private async Task<Dictionary<string, int>> SyncSetsAsync(int gameId, CancellationToken ct)
        {
            var remote = await _scryfall.GetAllSetsAsync();
            var existing = await Db.CardSets.IgnoreQueryFilters().Where(s => s.GameId == gameId).ToListAsync(ct);
            var byCode = existing.GroupBy(s => s.Code, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
            foreach (var rs in remote)
            {
                if (string.IsNullOrEmpty(rs.Code)) continue;
                if (!byCode.TryGetValue(rs.Code, out var set))
                {
                    set = new CardSet { GameId = gameId };
                    Db.CardSets.Add(set);
                    byCode[rs.Code] = set;
                }
                _scryfall.MapScryfallToCardSet(rs, set);
            }
            await Db.SaveChangesAsync(ct);
            var ids = byCode.ToDictionary(kv => kv.Key, kv => kv.Value.Id, StringComparer.OrdinalIgnoreCase);
            Db.ChangeTracker.Clear();
            return ids;
        }

        private async Task<BulkSyncResult> FlushAsync(int gameId, Dictionary<string, int> setIds, List<ScryfallCard> batch, CancellationToken ct)
        {
            var missing = batch.Where(c => !setIds.ContainsKey(c.SetCode))
                .GroupBy(c => c.SetCode.ToUpperInvariant()).ToDictionary(g => g.Key, g => g.First().SetName);
            if (missing.Count > 0)
                foreach (var (code, id) in await EnsureSetsByCodeAsync(gameId, missing, ct)) setIds[code] = id;

            return await UpsertBatchAsync(batch,
                c => c.Id,
                keys => Db.CardInfos.IgnoreQueryFilters().Where(ci => ci.ScryfallId != null && keys.Contains(ci.ScryfallId)),
                ci => ci.ScryfallId,
                c => setIds[c.SetCode],
                (c, ci) => _scryfall.MapScryfallToCardInfo(c, ci),
                ct);
        }
    }

    // ------------------------------------------------------------------ Pokémon

    /// <summary>
    /// Pokémon: tutto il catalogo a pagine da 250 carte (circa 80 richieste), più l'elenco dei set.
    /// Senza chiave l'API concede 30 richieste al minuto: si aspetta tra una pagina e l'altra.
    /// pokemontcg.io chiude il 1/3/2027: per cambiare fonte basta sostituire questa classe.
    /// </summary>
    public class PokemonBulkSource : BulkCatalogSource
    {
        public const string BaseUrl = "https://api.pokemontcg.io/v2/";
        public const int PageSize = 250;
        private readonly IPokemonTcgService _api;

        public PokemonBulkSource(ApplicationDbContext db, IHttpClientFactory http, IPokemonTcgService api, ILogger<PokemonBulkSource> logger)
            : base(db, http, logger) => _api = api;

        public override string Key => "pokemon";
        /// <summary>Pausa tra le pagine e tra i tentativi (sovrascrivibili nei test).</summary>
        public TimeSpan? PageDelay { get; set; }
        public TimeSpan? RetryDelay { get; set; }

        public override async Task<BulkSyncResult> SyncAsync(CancellationToken ct = default)
        {
            var apiKey = await Db.AppConfigKeys.AsNoTracking()
                .Where(k => k.ServiceName == "PokemonTcg" && k.KeyName == "ApiKey" && k.IsActive && !k.IsDeleted)
                .Select(k => k.KeyValue).FirstOrDefaultAsync(ct);
            var delay = PageDelay ?? (string.IsNullOrEmpty(apiKey) ? TimeSpan.FromSeconds(2.1) : TimeSpan.FromMilliseconds(300));
            var client = Client();

            async Task<PokemonTcgResponse<List<T>>> Page<T>(string path)
            {
                // pokemontcg.io (in chiusura) risponde spesso 500/502: fino a 5 tentativi con attesa crescente
                for (var attempt = 1; ; attempt++)
                {
                    using var request = new HttpRequestMessage(HttpMethod.Get, BaseUrl + path);
                    if (!string.IsNullOrEmpty(apiKey)) request.Headers.Add("X-Api-Key", apiKey);
                    using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
                    var retryable = (int)response.StatusCode >= 500 || response.StatusCode == System.Net.HttpStatusCode.TooManyRequests;
                    if (retryable && attempt < 5)
                    {
                        await Task.Delay(RetryDelay ?? TimeSpan.FromSeconds(10 * attempt * attempt), ct);
                        continue;
                    }
                    await EnsureSuccessAsync(response, BaseUrl + path, ct);
                    await using var body = await response.Content.ReadAsStreamAsync(ct);
                    return await JsonSerializer.DeserializeAsync<PokemonTcgResponse<List<T>>>(body, JsonOptions, ct)
                           ?? throw new InvalidOperationException("Risposta vuota da pokemontcg.io");
                }
            }

            var gameId = await EnsureGameAsync("Pokémon TCG", "The Pokémon Company", "Il gioco di carte collezionabili dei Pokémon, il TCG più venduto al mondo", ct);

            // Set: una pagina basta (meno di 250)
            var sets = (await Page<PokemonTcgSet>($"sets?pageSize={PageSize}")).Data ?? new List<PokemonTcgSet>();
            var existingSets = await Db.CardSets.IgnoreQueryFilters().Where(s => s.GameId == gameId && s.PokemonTcgId != null).ToListAsync(ct);
            var setById = existingSets.GroupBy(s => s.PokemonTcgId!).ToDictionary(g => g.Key, g => g.First());
            foreach (var rs in sets)
            {
                if (!setById.TryGetValue(rs.Id, out var set))
                {
                    set = new CardSet { GameId = gameId };
                    Db.CardSets.Add(set);
                    setById[rs.Id] = set;
                }
                _api.MapToCardSet(rs, set);
            }
            await Db.SaveChangesAsync(ct);
            var setIds = setById.ToDictionary(kv => kv.Key, kv => kv.Value.Id);
            Db.ChangeTracker.Clear();

            var total = BulkSyncResult.Empty;
            for (var page = 1; ; page++)
            {
                await Task.Delay(delay, ct);
                var response = await Page<PokemonTcgCard>($"cards?page={page}&pageSize={PageSize}&orderBy=id");
                var cards = (response.Data ?? new List<PokemonTcgCard>()).Where(c => c.Set != null && setIds.ContainsKey(c.Set.Id)).ToList();
                total = total.Add(await UpsertBatchAsync(cards,
                    c => c.Id,
                    keys => Db.CardInfos.IgnoreQueryFilters().Where(ci => ci.PokemonTcgId != null && keys.Contains(ci.PokemonTcgId)),
                    ci => ci.PokemonTcgId,
                    c => setIds[c.Set!.Id],
                    (c, ci) => _api.MapToCardInfo(c, ci),
                    ct));
                var count = response.Data?.Count ?? 0;
                if (count < PageSize || (response.TotalCount is int totalCount && page * PageSize >= totalCount)) break;
            }
            return total;
        }
    }

    // ------------------------------------------------------------------ Yu-Gi-Oh!

    /// <summary>
    /// Yu-Gi-Oh!: tutto il database YGOPRODeck in una sola richiesta (prezzi compresi), come chiede la loro guida:
    /// scaricare e salvare in locale invece di chiedere una carta alla volta.
    /// </summary>
    public class YuGiOhBulkSource : BulkCatalogSource
    {
        public const string AllCardsUrl = "https://db.ygoprodeck.com/api/v7/cardinfo.php";
        private readonly IYuGiOhService _api;

        public YuGiOhBulkSource(ApplicationDbContext db, IHttpClientFactory http, IYuGiOhService api, ILogger<YuGiOhBulkSource> logger)
            : base(db, http, logger) => _api = api;

        public override string Key => "yugioh";

        public override async Task<BulkSyncResult> SyncAsync(CancellationToken ct = default)
        {
            var gameId = await EnsureGameAsync("Yu-Gi-Oh!", "Konami", "Il gioco di carte collezionabili basato sul manga e anime Yu-Gi-Oh!", ct);
            var cards = (await GetJsonAsync<YuGiOhResponse>(AllCardsUrl, ct)).Data;

            // Come l'import di una carta: il set è quello della prima stampa (MISC se non ne ha)
            static (string Code, string Name) FirstSet(YuGiOhCard c)
            {
                var first = c.CardSets?.FirstOrDefault();
                return (first?.SetCode ?? "MISC", first?.SetName ?? "Miscellaneous");
            }

            var total = BulkSyncResult.Empty;
            foreach (var batch in cards.Chunk(BatchSize))
            {
                var wanted = batch.Select(FirstSet).GroupBy(s => s.Code, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First().Name, StringComparer.OrdinalIgnoreCase);
                var setIds = await EnsureYuGiOhSetsAsync(gameId, wanted, ct);
                total = total.Add(await UpsertBatchAsync(batch,
                    c => c.Id.ToString(),
                    keys =>
                    {
                        var ids = keys.Select(int.Parse).ToList();
                        return Db.CardInfos.IgnoreQueryFilters().Where(ci => ci.YuGiOhId != null && ids.Contains(ci.YuGiOhId.Value));
                    },
                    ci => ci.YuGiOhId?.ToString(),
                    c => setIds[FirstSet(c).Code],
                    (c, ci) => _api.MapToCardInfo(c, ci),
                    ct));
            }
            return total;
        }

        /// <summary>I set Yu-Gi-Oh! si riconoscono dal codice di stampa YGOPRODeck (YuGiOhSetCode).</summary>
        private async Task<Dictionary<string, int>> EnsureYuGiOhSetsAsync(int gameId, Dictionary<string, string> wanted, CancellationToken ct)
        {
            var codes = wanted.Keys.ToList();
            var existing = await Db.CardSets.IgnoreQueryFilters()
                .Where(s => s.GameId == gameId && s.YuGiOhSetCode != null && codes.Contains(s.YuGiOhSetCode))
                .Select(s => new { s.YuGiOhSetCode, s.Id }).ToListAsync(ct);
            var map = existing.GroupBy(s => s.YuGiOhSetCode!, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First().Id, StringComparer.OrdinalIgnoreCase);
            var added = new List<CardSet>();
            foreach (var (code, name) in wanted)
            {
                if (map.ContainsKey(code)) continue;
                var set = new CardSet { GameId = gameId, Code = code.ToUpperInvariant(), Name = name, YuGiOhSetCode = code, YuGiOhUpdatedAt = DateTime.UtcNow };
                Db.CardSets.Add(set);
                added.Add(set);
            }
            if (added.Count > 0)
            {
                await Db.SaveChangesAsync(ct);
                foreach (var s in added) map[s.YuGiOhSetCode!] = s.Id;
                Db.ChangeTracker.Clear();
            }
            return map;
        }
    }

    // ------------------------------------------------------------------ One Piece

    /// <summary>One Piece: gli elenchi completi di optcgapi (espansioni, mazzi base, promo), tre richieste in tutto.</summary>
    public class OnePieceBulkSource : BulkCatalogSource
    {
        public static readonly string[] AllCardsPaths = { "api/allSetCards/", "api/allSTCards/", "api/allPromoCards/" };
        private readonly IOnePieceTcgService _api;
        private readonly IExchangeRates _fx;
        private readonly IConfiguration? _configuration;

        public OnePieceBulkSource(ApplicationDbContext db, IHttpClientFactory http, IOnePieceTcgService api, IExchangeRates fx,
            ILogger<OnePieceBulkSource> logger, IConfiguration? configuration = null)
            : base(db, http, logger)
        {
            _api = api;
            _fx = fx;
            _configuration = configuration;
        }

        public override string Key => "onepiece";

        public override async Task<BulkSyncResult> SyncAsync(CancellationToken ct = default)
        {
            var gameId = await EnsureGameAsync("One Piece TCG", "Bandai", "Il gioco di carte collezionabili basato sul manga e anime One Piece", ct);
            var rate = await _fx.UsdToEurAsync(ct);
            var template = OnePieceImageSource.Template(_configuration);

            var all = new List<(OnePieceCard Card, string SetName)>();
            var read = 0;
            foreach (var path in AllCardsPaths)
            {
                try
                {
                    var list = await GetJsonAsync<List<OptcgApiCard>>(OnePieceTcgService.BaseUrl.TrimEnd('/') + "/" + path, ct);
                    all.AddRange(list.Select(c => (OnePieceTcgService.Map(c, rate, template), c.SetName ?? string.Empty)));
                    read++;
                }
                catch (HttpRequestException ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
                {
                    // Un elenco documentato può mancare (es. le promo): si va avanti con gli altri
                    Logger.LogWarning("Elenco One Piece {Path} non disponibile", path);
                }
                await Task.Delay(300, ct);
            }
            if (read == 0) throw new InvalidOperationException("Nessun elenco One Piece disponibile");

            static string SetCode(OnePieceCard c)
            {
                var dash = c.Code.IndexOf('-');
                return (dash > 0 ? c.Code[..dash] : c.Code).ToUpperInvariant();
            }

            var total = BulkSyncResult.Empty;
            foreach (var batch in all.Where(x => !string.IsNullOrWhiteSpace(x.Card.Code)).Chunk(BatchSize))
            {
                var wanted = batch.GroupBy(x => SetCode(x.Card)).ToDictionary(g => g.Key, g => g.First().SetName, StringComparer.OrdinalIgnoreCase);
                var setIds = await EnsureSetsByCodeAsync(gameId, wanted, ct);
                total = total.Add(await UpsertBatchAsync(batch,
                    x => x.Card.Code,
                    keys => Db.CardInfos.IgnoreQueryFilters().Where(ci => ci.OnePieceTcgId != null && keys.Contains(ci.OnePieceTcgId)),
                    ci => ci.OnePieceTcgId,
                    x => setIds[SetCode(x.Card)],
                    (x, ci) => _api.MapToCardInfo(x.Card, ci),
                    ct));
            }
            return total;
        }
    }

    // ------------------------------------------------------------------ Lorcana

    /// <summary>Lorcana: l'elenco dei set e, per ognuno, tutte le sue carte (Lorcast chiede 50–100 ms tra le richieste).</summary>
    public class LorcanaBulkSource : BulkCatalogSource
    {
        private readonly LorcanaProvider _provider;
        private readonly IExchangeRates _fx;

        public LorcanaBulkSource(ApplicationDbContext db, IHttpClientFactory http, LorcanaProvider provider, IExchangeRates fx, ILogger<LorcanaBulkSource> logger)
            : base(db, http, logger)
        {
            _provider = provider;
            _fx = fx;
        }

        public override string Key => "lorcana";

        public override async Task<BulkSyncResult> SyncAsync(CancellationToken ct = default)
        {
            var gameId = await EnsureGameAsync(_provider.GameName, _provider.Publisher, _provider.Description, ct);
            var rate = await _fx.UsdToEurAsync(ct);
            var sets = (await GetJsonAsync<LorcanaProvider.LorcastSetList>(LorcanaProvider.BaseUrl + "sets", ct)).Results ?? new();

            var total = BulkSyncResult.Empty;
            foreach (var s in sets.Where(s => !string.IsNullOrWhiteSpace(s.Code)))
            {
                await Task.Delay(150, ct);
                var cards = (await GetJsonAsync<List<LorcanaProvider.LorcastCard>>($"{LorcanaProvider.BaseUrl}sets/{Uri.EscapeDataString(s.Code!)}/cards", ct))
                    .Select(c => LorcanaProvider.Map(c, rate)).ToList();
                var setIds = await EnsureSetsByCodeAsync(gameId, new Dictionary<string, string> { [s.Code!.Trim()] = s.Name ?? s.Code! }, ct);
                var setId = setIds[s.Code!.Trim()];
                foreach (var batch in cards.Chunk(BatchSize))
                    total = total.Add(await UpsertBatchAsync(batch,
                        c => c.ExternalId,
                        keys => Db.CardInfos.IgnoreQueryFilters().Where(ci => ci.CatalogSource == Key && ci.ExternalId != null && keys.Contains(ci.ExternalId)),
                        ci => ci.ExternalId,
                        _ => setId,
                        (c, ci) =>
                        {
                            ci.CatalogSource = Key;
                            ci.ExternalId = c.ExternalId;
                            CatalogStore.Apply(c, ci);
                        },
                        ct));
            }
            return total;
        }
    }
}
