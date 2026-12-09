using CardExchange.API.Services.Catalog;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CardExchange.API.Controllers
{
    /// <summary>
    /// Catalogo comune a tutti i giochi gestiti da un provider (es. Lorcana): ricerca e aggiunta di una carta.
    /// I giochi storici mantengono anche i loro endpoint dedicati.
    /// </summary>
    [ApiController]
    [Route("api/catalog")]
    [Authorize]
    public class CatalogController : ControllerBase
    {
        private readonly ICatalogRegistry _registry;
        private readonly LocalCatalogSearch _localSearch;
        private readonly ILogger<CatalogController> _logger;

        public CatalogController(ICatalogRegistry registry, LocalCatalogSearch localSearch, ILogger<CatalogController> logger)
        {
            _registry = registry;
            _localSearch = localSearch;
            _logger = logger;
        }

        /// <summary>
        /// Quando sono stati aggiornati carte e prezzi di ogni gioco (recupero notturno). pricesUpdatedAt è il più
        /// vecchio tra gli ultimi aggiornamenti riusciti: l'avviso sui prezzi mostra quella data.
        /// </summary>
        [HttpGet("sync-status")]
        [AllowAnonymous]
        [ResponseCache(Duration = 300)]
        public async Task<IActionResult> SyncStatus([FromServices] CardExchange.API.Services.Catalog.Bulk.CatalogBulkSync sync, CancellationToken ct = default)
        {
            var games = await sync.StatusAsync(ct);
            var times = games.Where(g => g.LastSuccessAt != null).Select(g => g.LastSuccessAt!.Value).ToList();
            return Ok(new { pricesUpdatedAt = times.Count > 0 ? times.Min() : (DateTime?)null, games });
        }

        /// <summary>Avvia subito il recupero completo (ad esempio al primo avvio): gira in background, può durare parecchi minuti.</summary>
        [HttpPost("sync")]
        [Authorize(Roles = "Admin,SuperAdmin")]
        public IActionResult StartSync([FromServices] IServiceScopeFactory scopes, [FromServices] IConfiguration configuration, [FromQuery] string? game = null)
        {
            var options = configuration.GetSection(CardExchange.API.Services.Catalog.Bulk.CatalogSyncOptions.Section)
                .Get<CardExchange.API.Services.Catalog.Bulk.CatalogSyncOptions>() ?? new();
            if (!string.IsNullOrWhiteSpace(game)) options.Games = new[] { game.Trim() };
            _ = Task.Run(async () =>
            {
                using var scope = scopes.CreateScope();
                try
                {
                    await scope.ServiceProvider.GetRequiredService<CardExchange.API.Services.Catalog.Bulk.CatalogBulkSync>().RunAsync(options);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Recupero completo avviato a mano non riuscito");
                }
            });
            return Accepted(new { message = "Recupero avviato: segui l'avanzamento in sync-status." });
        }

        [HttpGet("providers")]
        [AllowAnonymous]
        public IActionResult Providers() =>
            Ok(_registry.All.Select(p => new { key = p.Key, gameName = p.GameName, importHint = p.ImportHint }));

        [HttpGet("{key}/search")]
        public async Task<IActionResult> Search(string key, [FromQuery] string q, [FromQuery] int limit = 20, CancellationToken ct = default)
        {
            var provider = _registry.Get(key);
            if (provider == null) return NotFound(new { message = "Gioco non supportato" });
            if (string.IsNullOrWhiteSpace(q) || q.Trim().Length < 2) return BadRequest(new { message = "Scrivi almeno 2 caratteri" });
            limit = Math.Clamp(limit, 1, 50);
            // Giochi con il catalogo copiato ogni notte: si cerca nel database, senza chiamare la fonte esterna
            if (provider is GenericCatalogProvider)
            {
                var local = await _localSearch.SearchAsync(provider.Key, q.Trim(), 0, limit, ct);
                if (local != null && local.Total > 0)
                    return Ok(new { cards = local.Cards.Select(ToCatalogCard) });
            }
            try
            {
                var cards = await provider.SearchAsync(q.Trim(), limit, ct);
                return Ok(new { cards });
            }
            catch (HttpRequestException ex)
            {
                _logger.LogWarning(ex, "Ricerca {Key} non riuscita", key);
                return StatusCode(StatusCodes.Status502BadGateway, new { message = "Il catalogo non risponde, riprova tra poco." });
            }
        }

        /// <summary>Scheda salvata dal recupero notturno, nella stessa forma della ricerca sulla fonte esterna.</summary>
        private static CatalogCard ToCatalogCard(CardExchange.Core.Entities.CardInfo ci) => new()
        {
            ExternalId = ci.ExternalId ?? string.Empty,
            Name = ci.Name,
            Subtitle = ci.TypeLine,
            SetCode = ci.CardSet?.Code,
            SetName = ci.CardSet?.Name,
            Number = ci.CardNumber,
            Rarity = ci.Rarity,
            Type = ci.Type,
            Text = ci.Description,
            ImageSmall = ci.ImageSmall,
            ImageLarge = ci.ImageLarge ?? ci.ImageNormal,
            PriceEur = ci.PriceEur,
            PriceEurFoil = ci.PriceEurFoil,
            PriceUsd = ci.PriceUsd,
            PriceUsdFoil = ci.PriceUsdFoil,
        };

        public class ImportRequest
        {
            public string ExternalId { get; set; } = string.Empty;
        }

        [HttpPost("{key}/import")]
        public async Task<IActionResult> Import(string key, [FromBody] ImportRequest request, CancellationToken ct = default)
        {
            var provider = _registry.Get(key);
            if (provider == null) return NotFound(new { message = "Gioco non supportato" });
            if (string.IsNullOrWhiteSpace(request.ExternalId) || request.ExternalId.Length > 100)
                return BadRequest(new { message = "Identificativo della carta non valido" });
            var result = await provider.ImportAsync(request.ExternalId.Trim(), ct);
            if (result == null) return NotFound(new { message = "Impossibile recuperare la carta dal catalogo in questo momento: riprova tra qualche istante." });
            return Ok(new { cardInfoId = result.CardInfoId, isNew = result.IsNew });
        }
    }
}
