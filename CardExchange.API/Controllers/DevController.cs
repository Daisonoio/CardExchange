using CardExchange.API.Services.Catalog.Bulk;
using CardExchange.API.Services.Prices;
using CardExchange.API.Services.Seeding;
using CardExchange.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CardExchange.API.Controllers
{
    /// <summary>
    /// Strumenti solo per lo sviluppo: fuori dall'ambiente Development rispondono sempre 404.
    /// </summary>
    [ApiController]
    [AllowAnonymous]
    [Route("api/dev")]
    public class DevController : ControllerBase
    {
        private readonly ApplicationDbContext _context;
        private readonly IWebHostEnvironment _env;
        private readonly ILogger<DevController> _logger;

        public DevController(ApplicationDbContext context, IWebHostEnvironment env, ILogger<DevController> logger)
        {
            _context = context;
            _env = env;
            _logger = logger;
        }

        /// <summary>
        /// Crea gli utenti di prova mancanti (docs/utenti-di-test.md) e dice quali ci sono.
        /// Utile se all'avvio non sono stati creati: in caso di errore lo restituisce per intero.
        /// </summary>
        [HttpPost("test-users")]
        public async Task<IActionResult> SeedTestUsers()
        {
            if (!_env.IsDevelopment()) return NotFound();
            try
            {
                var report = await TestUsersSeeder.SeedAsync(_context, _logger);
                var present = await _context.Users.IgnoreQueryFilters()
                    .Where(u => report.Usernames.Contains(u.Username))
                    .Select(u => new { u.Username, u.Email, profileType = u.ProfileType.ToString(), u.IsActive })
                    .ToListAsync();
                return Ok(new
                {
                    created = report.Created,
                    password = TestUsersSeeder.Password,
                    database = _context.Database.GetDbConnection().Database,
                    users = present
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Creazione degli utenti di prova non riuscita");
                return StatusCode(500, new { message = ex.GetBaseException().Message, detail = ex.ToString() });
            }
        }
    
        // ------------------------------------------------------------------ Recupero notturno a mano

        /// <summary>Un solo recupero alla volta: due insieme scriverebbero le stesse carte.</summary>
        private static readonly SemaphoreSlim SyncGate = new(1, 1);
        private static object? _lastSync;
        private static string? _runningSince;

        /// <summary>
        /// Simula il lavoro notturno delle 02:30 per popolare il database locale, senza login.
        /// <c>game</c>: solo quel gioco (magic, pokemon, yugioh, onepiece, lorcana; vuoto = tutti).
        /// <c>full=true</c>: tutta la manutenzione notturna (catalogo, prezzi, storico, allarmi, prenotazioni), non solo il catalogo.
        /// <c>wait=true</c>: risponde a lavoro finito con l'esito (Magic può richiedere parecchi minuti); altrimenti parte in
        /// background e l'avanzamento si legge con GET /api/dev/catalog-sync.
        /// </summary>
        [HttpPost("catalog-sync")]
        public async Task<IActionResult> RunCatalogSync([FromServices] IServiceScopeFactory scopes, [FromServices] IConfiguration configuration,
            [FromQuery] string? game = null, [FromQuery] bool full = false, [FromQuery] bool wait = false)
        {
            if (!_env.IsDevelopment()) return NotFound();
            if (!await SyncGate.WaitAsync(0))
                return Conflict(new { message = "C'è già un recupero in corso", since = _runningSince });

            var syncOptions = configuration.GetSection(CatalogSyncOptions.Section).Get<CatalogSyncOptions>() ?? new CatalogSyncOptions();
            if (!string.IsNullOrWhiteSpace(game)) syncOptions.Games = new[] { game.Trim().ToLowerInvariant() };
            var maintenanceOptions = configuration.GetSection("Jobs:DailyMaintenance").Get<DailyMaintenanceOptions>() ?? new DailyMaintenanceOptions();
            _runningSince = DateTime.UtcNow.ToString("O");

            async Task<object> Run()
            {
                var started = DateTime.UtcNow;
                try
                {
                    using var scope = scopes.CreateScope();
                    object result;
                    if (full)
                    {
                        // Come alle 02:30: la manutenzione legge i giochi da Jobs:CatalogSync, quindi qui vale per tutti
                        result = await scope.ServiceProvider.GetRequiredService<DailyMaintenance>().RunAsync(maintenanceOptions);
                    }
                    else
                    {
                        var sync = scope.ServiceProvider.GetRequiredService<CatalogBulkSync>();
                        var succeeded = await sync.RunAsync(syncOptions);
                        result = new { succeeded, games = await sync.StatusAsync() };
                    }
                    _lastSync = new { startedAt = started, finishedAt = DateTime.UtcNow, full, game, ok = true, result };
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Recupero del catalogo avviato a mano non riuscito");
                    _lastSync = new { startedAt = started, finishedAt = DateTime.UtcNow, full, game, ok = false, error = ex.GetBaseException().Message };
                }
                finally
                {
                    _runningSince = null;
                    SyncGate.Release();
                }
                return _lastSync!;
            }

            if (wait) return Ok(await Run());
            _ = Task.Run(Run);
            return Accepted(new { message = "Recupero avviato: l'avanzamento è in GET /api/dev/catalog-sync", full, game });
        }

        /// <summary>Se un recupero è in corso, l'esito dell'ultimo avviato a mano e lo stato di ogni gioco.</summary>
        [HttpGet("catalog-sync")]
        public async Task<IActionResult> CatalogSyncStatus([FromServices] CatalogBulkSync sync)
        {
            if (!_env.IsDevelopment()) return NotFound();
            var cards = await _context.CardInfos.AsNoTracking()
                .GroupBy(ci => ci.CardSet.Game.Name).Select(g => new { game = g.Key, cards = g.Count() }).ToListAsync();
            // Ultimo tentativo di ogni gioco, con il motivo se è fallito
            var runs = await _context.CatalogSyncRuns.AsNoTracking().OrderByDescending(r => r.Id).Take(200).ToListAsync();
            var lastRuns = runs.GroupBy(r => r.GameKey).Select(g => g.First()).Select(r => new
            {
                game = r.GameKey, r.StartedAt, r.FinishedAt, r.Succeeded, r.Cards, r.Created, r.PricesChanged,
                error = r.Error,
                running = r.FinishedAt == null
            }).ToList();
            return Ok(new { running = _runningSince != null, runningSince = _runningSince, last = _lastSync, games = await sync.StatusAsync(), lastRuns, cards });
        }
    }
}
