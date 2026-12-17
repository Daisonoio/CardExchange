using System.Security.Claims;
using CardExchange.API.Services.Stores;
using CardExchange.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CardExchange.API.Controllers
{
    /// <summary>"Avvisami quando arriva": richieste di una carta a un negozio.</summary>
    [ApiController]
    [Authorize]
    public class StoreCardRequestsController : ControllerBase
    {
        private readonly ApplicationDbContext _context;
        private readonly StoreCardRequestService _requests;

        public StoreCardRequestsController(ApplicationDbContext context, StoreCardRequestService requests)
        {
            _context = context;
            _requests = requests;
        }

        public record CreateRequest(int CardInfoId);

        private static object Dto(CardExchange.Core.Entities.StoreCardRequest r) => new
        {
            id = r.Id,
            storeId = r.StoreId,
            storeName = r.Store?.Name,
            cardInfoId = r.CardInfoId,
            cardName = r.CardInfo?.Name,
            setName = r.CardInfo?.CardSet?.Name,
            imageUrl = r.CardInfo == null ? null
                : r.CardInfo.ImageSmall ?? r.CardInfo.PokemonImageSmall ?? r.CardInfo.YuGiOhImageSmall ?? r.CardInfo.OnePieceImageSmall ?? r.CardInfo.ImageUrl,
            createdAt = r.CreatedAt,
            expiresAt = r.ExpiresAt
        };

        /// <summary>Chiede al negozio una carta che oggi non ha disponibile.</summary>
        [HttpPost("api/stores/{storeId:int}/card-requests")]
        [CardExchange.API.Services.Metrics.TrackFeature("cardRequest.create")]
        public async Task<IActionResult> Create(int storeId, [FromBody] CreateRequest request)
        {
            try
            {
                var r = await _requests.CreateAsync(storeId, CurrentUserId(), request.CardInfoId, DateTime.UtcNow);
                var mine = await _requests.MineAsync(CurrentUserId(), storeId, DateTime.UtcNow);
                return Ok(Dto(mine.FirstOrDefault(x => x.Id == r.Id) ?? r));
            }
            catch (StoreCardRequestException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        /// <summary>Le mie richieste attive (in un negozio con storeId, altrimenti in tutti).</summary>
        [HttpGet("api/card-requests/mine")]
        public async Task<IActionResult> Mine([FromQuery] int? storeId) =>
            Ok((await _requests.MineAsync(CurrentUserId(), storeId, DateTime.UtcNow)).Select(Dto));

        [HttpDelete("api/card-requests/{id:int}")]
        public async Task<IActionResult> Cancel(int id)
        {
            try
            {
                await _requests.CancelAsync(id, CurrentUserId(), DateTime.UtcNow);
                return NoContent();
            }
            catch (StoreCardRequestException ex)
            {
                return NotFound(new { message = ex.Message });
            }
        }

        /// <summary>Per il titolare: carte richieste dai clienti, solo quelle con almeno 3 persone (mai chi ha chiesto).</summary>
        [HttpGet("api/stores/{storeId:int}/card-requests/demand")]
        public async Task<IActionResult> Demand(int storeId)
        {
            var store = await _context.Stores.AsNoTracking().FirstOrDefaultAsync(s => s.Id == storeId);
            if (store == null) return NotFound(new { message = "Negozio non trovato" });
            if (store.OwnerId != CurrentUserId()) return Forbid();
            var (cards, totalPeople, hiddenCards) = await _requests.DemandAsync(storeId, DateTime.UtcNow);
            return Ok(new { minPeople = StoreCardRequestService.MinPeopleShown, totalPeople, hiddenCards, cards });
        }

        private int CurrentUserId() =>
            int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id) ? id : 0;
    }
}
