using CardExchange.Core.Entities;
using CardExchange.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace CardExchange.API.Services.Catalog.Bulk
{
    public class CatalogSyncOptions
    {
        public const string Section = "Jobs:CatalogSync";
        /// <summary>Recupero notturno del catalogo completo (carte e prezzi) di tutti i giochi.</summary>
        public bool Enabled { get; set; } = true;
        /// <summary>Giochi da scaricare (chiavi); vuoto = tutti.</summary>
        public string[] Games { get; set; } = Array.Empty<string>();
        public int BatchSize { get; set; } = BulkCatalogSource.DefaultBatchSize;
        /// <summary>
        /// All'avvio scarica subito i giochi che non hanno mai avuto un recupero riuscito (database nuovo), senza aspettare la notte:
        /// fino ad allora la ricerca dipenderebbe dalle fonti esterne.
        /// </summary>
        public bool SyncMissingOnStartup { get; set; } = true;
    }

    /// <summary>Ultimo aggiornamento riuscito dei prezzi di un gioco.</summary>
    public record CatalogSyncStatus(string GameKey, DateTime? LastSuccessAt, int Cards, bool LastRunFailed);

    /// <summary>
    /// Recupero notturno: un gioco alla volta, ognuno con la sua fonte. Se una fonte non risponde gli altri giochi
    /// si aggiornano comunque e per quel gioco restano i prezzi della notte prima. Ogni esecuzione è registrata.
    /// </summary>
    public class CatalogBulkSync
    {
        private readonly ApplicationDbContext _db;
        private readonly IEnumerable<IBulkCatalogSource> _sources;
        private readonly ILogger<CatalogBulkSync> _logger;

        public CatalogBulkSync(ApplicationDbContext db, IEnumerable<IBulkCatalogSource> sources, ILogger<CatalogBulkSync> logger)
        {
            _db = db;
            _sources = sources;
            _logger = logger;
        }

        /// <summary>Scarica i giochi indicati; restituisce le chiavi di quelli aggiornati con successo.</summary>
        public async Task<IReadOnlyList<string>> RunAsync(CatalogSyncOptions options, CancellationToken ct = default)
        {
            // Notte, primo avvio, amministratore e strumento di sviluppo: un recupero alla volta, gli altri aspettano
            await RunGate.WaitAsync(ct);
            try
            {
                return await RunLockedAsync(options, ct);
            }
            finally
            {
                RunGate.Release();
            }
        }

        private static readonly SemaphoreSlim RunGate = new(1, 1);

        private async Task<IReadOnlyList<string>> RunLockedAsync(CatalogSyncOptions options, CancellationToken ct)
        {
            var succeeded = new List<string>();
            foreach (var source in _sources)
            {
                if (options.Games.Length > 0 && !options.Games.Contains(source.Key, StringComparer.OrdinalIgnoreCase)) continue;
                ct.ThrowIfCancellationRequested();
                if (source is BulkCatalogSource bulk) bulk.BatchSize = Math.Clamp(options.BatchSize, 50, 5000);

                var run = new CatalogSyncRun { GameKey = source.Key, StartedAt = DateTime.UtcNow };
                _db.CatalogSyncRuns.Add(run);
                await _db.SaveChangesAsync(ct);
                var runId = run.Id;
                _db.ChangeTracker.Clear();

                BulkSyncResult? result = null;
                string? error = null;
                try
                {
                    result = await source.SyncAsync(ct);
                    succeeded.Add(source.Key);
                    _logger.LogInformation("Catalogo {Game} aggiornato: {Cards} carte, {Created} nuove, {Changed} prezzi cambiati",
                        source.Key, result.Cards, result.Created, result.PricesChanged);
                }
                catch (Exception ex) when (!ct.IsCancellationRequested)
                {
                    // La causa vera (es. errore del database) è spesso nell'eccezione interna
                    var root = ex.GetBaseException();
                    var message = root == ex ? ex.Message : $"{ex.Message} → {root.Message}";
                    error = message.Length > 1000 ? message[..1000] : message;
                    _logger.LogError(ex, "Recupero del catalogo {Game} non riuscito: restano i dati della notte prima", source.Key);
                }
                finally
                {
                    _db.ChangeTracker.Clear();
                }

                var saved = await _db.CatalogSyncRuns.FirstAsync(r => r.Id == runId, CancellationToken.None);
                saved.FinishedAt = DateTime.UtcNow;
                saved.Succeeded = result != null;
                saved.Cards = result?.Cards ?? 0;
                saved.Created = result?.Created ?? 0;
                saved.PricesChanged = result?.PricesChanged ?? 0;
                saved.Error = error;
                await _db.SaveChangesAsync(CancellationToken.None);
                _db.ChangeTracker.Clear();
            }
            return succeeded;
        }

        /// <summary>Giochi senza nessun recupero completo riuscito.</summary>
        public async Task<string[]> MissingGamesAsync(CancellationToken ct = default)
        {
            var done = await _db.CatalogSyncRuns.AsNoTracking()
                .Where(r => r.Succeeded && r.Cards > 0).Select(r => r.GameKey).Distinct().ToListAsync(ct);
            return _sources.Select(s => s.Key).Where(k => !done.Contains(k, StringComparer.OrdinalIgnoreCase)).ToArray();
        }

        /// <summary>Per ogni gioco: ultimo aggiornamento riuscito e se l'ultimo tentativo è fallito.</summary>
        public async Task<IReadOnlyList<CatalogSyncStatus>> StatusAsync(CancellationToken ct = default)
        {
            var runs = await _db.CatalogSyncRuns.AsNoTracking()
                .Where(r => r.FinishedAt != null)
                .GroupBy(r => r.GameKey)
                .Select(g => new
                {
                    GameKey = g.Key,
                    LastSuccessAt = g.Where(r => r.Succeeded).Max(r => r.FinishedAt),
                    LastAt = g.Max(r => r.FinishedAt)
                })
                .ToListAsync(ct);
            var result = new List<CatalogSyncStatus>();
            foreach (var r in runs)
            {
                var cards = r.LastSuccessAt == null ? 0 : await _db.CatalogSyncRuns.AsNoTracking()
                    .Where(x => x.GameKey == r.GameKey && x.Succeeded && x.FinishedAt == r.LastSuccessAt)
                    .Select(x => x.Cards).FirstOrDefaultAsync(ct);
                result.Add(new CatalogSyncStatus(r.GameKey,
                    r.LastSuccessAt.HasValue ? DateTime.SpecifyKind(r.LastSuccessAt.Value, DateTimeKind.Utc) : null,
                    cards, r.LastAt > r.LastSuccessAt || r.LastSuccessAt == null));
            }
            return result.OrderBy(r => r.GameKey).ToList();
        }
    }

    /// <summary>
    /// Primo riempimento del catalogo: poco dopo l'avvio scarica i giochi mai recuperati per intero (<see cref="CatalogSyncOptions.SyncMissingOnStartup"/>).
    /// </summary>
    public class CatalogFirstSyncHostedService : BackgroundService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly IConfiguration _configuration;
        private readonly ILogger<CatalogFirstSyncHostedService> _logger;

        public CatalogFirstSyncHostedService(IServiceScopeFactory scopeFactory, IConfiguration configuration, ILogger<CatalogFirstSyncHostedService> logger)
        {
            _scopeFactory = scopeFactory;
            _configuration = configuration;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            var options = _configuration.GetSection(CatalogSyncOptions.Section).Get<CatalogSyncOptions>() ?? new CatalogSyncOptions();
            if (!options.Enabled || !options.SyncMissingOnStartup) return;
            try
            {
                // Lascia finire l'avvio (migrazioni, dati iniziali) prima di scaricare
                await Task.Delay(TimeSpan.FromSeconds(20), stoppingToken);
                using var scope = _scopeFactory.CreateScope();
                var sync = scope.ServiceProvider.GetRequiredService<CatalogBulkSync>();
                var missing = await sync.MissingGamesAsync(stoppingToken);
                if (options.Games.Length > 0) missing = missing.Where(k => options.Games.Contains(k, StringComparer.OrdinalIgnoreCase)).ToArray();
                if (missing.Length == 0) return;
                _logger.LogInformation("Catalogo mai scaricato per {Games}: recupero completo avviato ora", string.Join(", ", missing));
                await sync.RunAsync(new CatalogSyncOptions { Games = missing, BatchSize = options.BatchSize }, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Primo recupero del catalogo non riuscito: si riprova la notte");
            }
        }
    }
}
