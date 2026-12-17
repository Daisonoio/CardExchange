using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using CardExchange.API.Services.Stores;
using CardExchange.Core.Entities;
using CardExchange.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CardExchange.API.Controllers
{
    /// <summary>"Offerta per chi scambia da te": impostazione del negozio, codice per chi si incontra lì, riscatto in cassa.</summary>
    [ApiController]
    [Authorize]
    public class TraderOffersController : ControllerBase
    {
        private readonly ApplicationDbContext _db;
        private readonly TraderOfferService _offers;

        public TraderOffersController(ApplicationDbContext db, TraderOfferService offers)
        {
            _db = db;
            _offers = offers;
        }

        public record SetOfferRequest([MaxLength(TraderOfferService.MaxTextLength)] string? Text, bool Active);
        public record RedeemRequest([Required] string Code, decimal? AmountEur);

        /// <summary>Offerta del negozio e riscatti degli ultimi 30 giorni (solo il titolare).</summary>
        [HttpGet("api/stores/{storeId:int}/trader-offer")]
        public async Task<IActionResult> Get(int storeId)
        {
            var store = await _db.Stores.AsNoTracking().FirstOrDefaultAsync(s => s.Id == storeId);
            if (store == null) return NotFound(new { message = "Negozio non trovato" });
            if (store.OwnerId != Me) return Forbid();
            var since = DateTime.UtcNow.AddDays(-30);
            var redeemed = await _db.TraderOfferCodes.AsNoTracking()
                .Where(c => c.StoreId == storeId && c.RedeemedAt >= since)
                .Select(c => c.AmountEur).ToListAsync();
            var given = await _db.TraderOfferCodes.CountAsync(c => c.StoreId == storeId && c.CreatedAt >= since);
            return Ok(new
            {
                text = store.TraderOffer,
                active = store.TraderOfferActive,
                last30Days = new { given, redeemed = redeemed.Count, amountEur = redeemed.Sum(a => a ?? 0) }
            });
        }

        [HttpPut("api/stores/{storeId:int}/trader-offer")]
        [CardExchange.API.Services.Metrics.TrackFeature("store.offer.save")]
        public async Task<IActionResult> Set(int storeId, [FromBody] SetOfferRequest request)
        {
            try
            {
                var store = await _offers.SetAsync(storeId, Me, request.Text, request.Active);
                return Ok(new { text = store.TraderOffer, active = store.TraderOfferActive });
            }
            catch (TraderOfferException ex) { return BadRequest(new { message = ex.Message }); }
            catch (UnauthorizedAccessException) { return Forbid(); }
        }

        [HttpPost("api/stores/{storeId:int}/trader-offer/redeem")]
        [CardExchange.API.Services.Metrics.TrackFeature("store.offer.redeem")]
        public async Task<IActionResult> Redeem(int storeId, [FromBody] RedeemRequest request)
        {
            try
            {
                var row = await _offers.RedeemAsync(storeId, Me, request.Code, request.AmountEur, DateTime.UtcNow);
                this.StoreActivity()?.Record(storeId, StoreActivityType.TraderOfferRedeemed, row.UserId, row.Id);
                return Ok(new { code = row.Code, offerText = row.OfferText, amountEur = row.AmountEur, redeemedAt = row.RedeemedAt });
            }
            catch (TraderOfferException ex) { return BadRequest(new { message = ex.Message }); }
            catch (UnauthorizedAccessException) { return Forbid(); }
        }

        /// <summary>Offerta e codice personale per un incontro confermato in un negozio con l'offerta attiva; 204 se non c'è.</summary>
        [HttpGet("api/tradeoffers/{tradeOfferId:int}/meetups/{meetupId:int}/store-offer")]
        public async Task<IActionResult> ForMeetup(int tradeOfferId, int meetupId)
        {
            var belongs = await _db.TradeMeetups.AnyAsync(m => m.Id == meetupId && m.TradeOfferId == tradeOfferId);
            if (!belongs) return NotFound(new { message = "Appuntamento non trovato" });
            var view = await _offers.ForMeetupAsync(meetupId, Me, DateTime.UtcNow);
            return view == null ? NoContent() : Ok(view);
        }

        private int Me => int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id) ? id : 0;
    }
}
