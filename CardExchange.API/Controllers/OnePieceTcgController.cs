using CardExchange.API.Authorization;
using CardExchange.API.DTOs.OnePieceTcg;
using CardExchange.API.Services;
using CardExchange.Core.Entities;
using CardExchange.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace CardExchange.API.Controllers
{
    /// <summary>
    /// Integrazione con ApiTCG per One Piece TCG — DB-first con cache aggressiva
    /// </summary>
    [ApiController]
    [Route("api/[controller]")]
    public class OnePieceTcgController : ControllerBase
    {
        private readonly CardExchange.API.Services.Catalog.OnePieceCatalogProvider _catalogProvider;
        private readonly IOnePieceTcgService _onePiece;
        private readonly ApplicationDbContext _context;
        private readonly CardExchange.API.Services.Catalog.LocalCatalogSearch _localSearch;
        private readonly ILogger<OnePieceTcgController> _logger;

        private const int StalenessHours = 24;

        public OnePieceTcgController(
            CardExchange.API.Services.Catalog.OnePieceCatalogProvider catalogProvider,
            IOnePieceTcgService onePiece,
            ApplicationDbContext context,
            CardExchange.API.Services.Catalog.LocalCatalogSearch localSearch,
            ILogger<OnePieceTcgController> logger)
        {
            _catalogProvider = catalogProvider;
            _onePiece = onePiece;
            _context = context;
            _localSearch = localSearch;
            _logger = logger;
        }

        // ================================================================
        // Ricerca — prima DB, fallback API
        // ================================================================

        /// <summary>
        /// Ricerca carte One Piece TCG nel catalogo OPTCG API; se non risponde, nel DB locale.
        /// </summary>
        [HttpGet("search")]
        [AllowAnonymous]
        public async Task<IActionResult> SearchCards([FromQuery] string q, [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
        {
            if (string.IsNullOrWhiteSpace(q) || q.Length < 2)
                return BadRequest(new { message = "Il termine di ricerca deve essere almeno 2 caratteri" });

            pageSize = Math.Clamp(pageSize, 1, 50);
            page = Math.Max(1, page);

            // 0. Catalogo completo copiato ogni notte: nessuna chiamata esterna e ricerca più tollerante
            var local = await _localSearch.SearchAsync("onepiece", q, (page - 1) * pageSize, pageSize, HttpContext.RequestAborted);
            if (local != null && local.Total > 0)
            {
                return Ok(new
                {
                    source = "catalog",
                    query = q,
                    page,
                    pageSize,
                    totalCount = local.Total,
                    totalPages = (local.Total + pageSize - 1) / pageSize,
                    cards = local.Cards.Select(MapToResponse)
                });
            }

            // 1. Catalogo completo (tutte le stampe). Prima si cercava nel DB locale, ma bastava una carta
            //    già importata per nascondere tutte le altre stampe con lo stesso nome.
            var result = await _onePiece.SearchCardsAsync(q, page);
            if (result != null)
            {
                return Ok(new
                {
                    source = "api",
                    query = q,
                    page = result.Page,
                    pageSize = result.Limit,
                    totalCount = result.Total,
                    totalPages = result.TotalPages,
                    cards = result.Data.Select(MapApiCardToResponse)
                });
            }

            // 2. Servizio non raggiungibile: le carte già presenti nel DB locale
            var onePieceGameId = await GetOnePieceGameIdAsync();
            if (onePieceGameId.HasValue)
            {
                var dbQuery = _context.CardInfos
                    .AsNoTracking()
                    .Where(ci => ci.CardSet.GameId == onePieceGameId.Value
                              && ci.OnePieceTcgId != null
                              && ci.Name.Contains(q));

                var totalLocal = await dbQuery.CountAsync();
                if (totalLocal > 0)
                {
                    var localCards = await dbQuery
                        .OrderBy(ci => ci.Name)
                        .Skip((page - 1) * pageSize)
                        .Take(pageSize)
                        .Select(ci => MapToResponse(ci))
                        .ToListAsync();

                    return Ok(new
                    {
                        source = "db",
                        query = q,
                        page,
                        pageSize,
                        totalCount = totalLocal,
                        cards = localCards
                    });
                }
            }

            return StatusCode(StatusCodes.Status502BadGateway, new { message = "Il catalogo One Piece non risponde, riprova tra poco." });
        }

        /// <summary>
        /// Ottieni carta per codice One Piece TCG (es. "OP06-014"). Serve da DB se presente, altrimenti API.
        /// </summary>
        [HttpGet("cards/{code}")]
        [AllowAnonymous]
        public async Task<IActionResult> GetCard(string code)
        {
            // 1. Cerca in DB
            var cardInfo = await _context.CardInfos
                .AsNoTracking()
                .Include(ci => ci.CardSet)
                .FirstOrDefaultAsync(ci => ci.OnePieceTcgId == code);

            if (cardInfo != null && !IsStale(cardInfo.OnePieceTcgUpdatedAt))
                return Ok(new { source = "db", card = MapToResponse(cardInfo) });

            // 2. Chiama API
            var apiCard = await _onePiece.GetCardByCodeAsync(code);
            if (apiCard == null)
            {
                if (cardInfo != null)
                    return Ok(new { source = "db_stale", card = MapToResponse(cardInfo) });

                return NotFound(new { message = $"Carta '{code}' non trovata" });
            }

            return Ok(new { source = "api", card = MapApiCardToResponse(apiCard) });
        }

        // ================================================================
        // Import — salva carta nel DB locale
        // ================================================================

        /// <summary>
        /// Importa una carta One Piece nel DB locale dall'API. Crea/aggiorna CardInfo + CardSet.
        /// </summary>
        [HttpPost("import")]
        [Authorize]
        public async Task<IActionResult> ImportCard([FromBody] OnePieceImportRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.Code))
                return BadRequest(new { message = "Il codice carta è obbligatorio (es. 'OP06-014')" });

            // La logica di import è nel provider di catalogo, condivisa con import CSV e catalogo generico
            var result = await _catalogProvider.ImportAsync(request.Code.Trim());
            if (result == null)
                return NotFound(new { message = "Impossibile recuperare la carta dal catalogo in questo momento: riprova tra qualche istante." });

            return Ok(new
            {
                message = result.IsNew ? "Carta importata con successo" : "Carta già presente nel DB",
                cardInfoId = result.CardInfoId,
                isNew = result.IsNew
            });
        }

        // ================================================================
        // Helpers
        // ================================================================

        private async Task<int?> GetOnePieceGameIdAsync()
        {
            var game = await _context.Games
                .AsNoTracking()
                .FirstOrDefaultAsync(g => g.Name == "One Piece TCG");
            return game?.Id;
        }

        private static bool IsStale(DateTime? lastUpdate)
        {
            if (!lastUpdate.HasValue) return true;
            return (DateTime.UtcNow - lastUpdate.Value).TotalHours > StalenessHours;
        }

        private static object MapToResponse(CardInfo ci)
        {
            return new
            {
                cardInfoId = ci.Id,
                code = ci.OnePieceTcgId,
                name = ci.Name,
                type = ci.Type,
                rarity = ci.Rarity,
                color = ci.OnePieceColor,
                cost = ci.OnePieceCost,
                power = ci.OnePiecePower,
                counter = ci.OnePieceCounter,
                family = ci.OnePieceFamily,
                ability = ci.OnePieceAbility,
                trigger = ci.OnePieceTrigger,
                images = new
                {
                    small = ci.OnePieceImageSmall,
                    large = ci.OnePieceImageLarge
                },
                setName = ci.CardSet?.Name,
                priceEur = ci.PriceEur,
                lastUpdated = ci.OnePieceTcgUpdatedAt
            };
        }

        private static object MapApiCardToResponse(OnePieceCard card)
        {
            return new
            {
                code = card.Code,
                name = card.Name,
                type = card.Type,
                rarity = card.Rarity,
                color = card.Color,
                cost = card.Cost,
                power = card.Power,
                counter = card.Counter,
                family = card.Family,
                ability = card.Ability,
                trigger = card.Trigger,
                attribute = card.Attribute?.Name,
                images = new
                {
                    small = card.Images?.Small,
                    large = card.Images?.Large
                },
                setName = card.Set?.Name,
                priceEur = card.PriceEur
            };
        }

        private int GetCurrentUserId()
        {
            var claim = User.FindFirst(ClaimTypes.NameIdentifier);
            return claim != null && int.TryParse(claim.Value, out var id) ? id : 0;
        }
    }

    // ================================================================
    // Request DTOs
    // ================================================================

    public class OnePieceImportRequest
    {
        public string Code { get; set; } = string.Empty;
    }
}
