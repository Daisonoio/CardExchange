using System.Security.Claims;
using CardExchange.API.Services;
using CardExchange.Core.Entities;
using CardExchange.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CardExchange.API.Controllers
{
    /// <summary>
    /// Appuntamenti che richiedono attenzione all'apertura del sito: proposte a cui rispondere (es. lo scambio appena
    /// accettato dall'altro con luogo e data) e incontri nelle prossime 24 ore (promemoria).
    /// </summary>
    [ApiController]
    [Authorize]
    public class MeetupAttentionController : ControllerBase
    {
        private readonly ApplicationDbContext _db;
        public MeetupAttentionController(ApplicationDbContext db) => _db = db;

        [HttpGet("api/meetups/attention")]
        public async Task<IActionResult> Get()
        {
            var me = int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id) ? id : 0;
            if (me == 0) return Unauthorized();
            var now = DateTime.UtcNow;

            var meetups = await _db.TradeMeetups.AsNoTracking()
                .Include(m => m.TradeOffer).ThenInclude(o => o.Sender)
                .Include(m => m.TradeOffer).ThenInclude(o => o.Receiver)
                .Where(m => (m.TradeOffer.SenderId == me || m.TradeOffer.ReceiverId == me)
                            && m.TradeOffer.Status == TradeOfferStatus.Accepted
                            && m.ScheduledAt > now
                            && (m.Status == MeetupStatus.Proposed || m.Status == MeetupStatus.Accepted))
                .OrderBy(m => m.ScheduledAt)
                .ToListAsync();

            object Dto(TradeMeetup m)
            {
                var o = m.TradeOffer;
                var other = o.SenderId == me ? o.Receiver : o.Sender;
                return new
                {
                    meetupId = m.Id,
                    tradeOfferId = o.Id,
                    otherUsername = other.Username,
                    scheduledAt = m.ScheduledAt,
                    locationName = m.LocationName,
                    address = m.Address,
                    status = m.Status.ToString(),
                    // Proposta nata con l'accettazione dello scambio: "ha accettato il tuo scambio e propone…"
                    withAcceptance = o.SenderId == me && o.ResponseDate != null && Math.Abs((m.CreatedAt - o.ResponseDate.Value).TotalMinutes) < 5,
                    proposedByMe = m.ProposedById == me
                };
            }

            return Ok(new
            {
                // Da confermare o cambiare: proposte dell'altro
                toAnswer = meetups.Where(m => m.Status == MeetupStatus.Proposed && m.ProposedById != me).Select(Dto),
                // Promemoria: incontri (confermati o in attesa) entro le prossime 24 ore
                upcoming = meetups.Where(m => m.ScheduledAt <= now + MeetupReminders.ReminderWindow
                                              && !(m.Status == MeetupStatus.Proposed && m.ProposedById != me)).Select(Dto)
            });
        }
    }
}
