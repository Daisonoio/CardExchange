using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using CardExchange.API.Services;
using CardExchange.API.Services.Moderation;
using CardExchange.Core.Entities;
using CardExchange.Core.Rules;
using CardExchange.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CardExchange.API.Controllers
{
    /// <summary>
    /// Esito degli scambi accettati: dopo 48 ore (o dopo l'appuntamento) si chiede a ciascuno se lo scambio è avvenuto.
    /// "Sì" usa la conferma a due parti già esistente; "No" chiede il motivo e chiude lo scambio come non completato.
    /// </summary>
    [ApiController]
    [Authorize]
    public class TradeOutcomesController : ControllerBase
    {
        private readonly ApplicationDbContext _db;
        private readonly INotificationService _notifications;
        private readonly ILogger<TradeOutcomesController> _logger;

        public TradeOutcomesController(ApplicationDbContext db, INotificationService notifications, ILogger<TradeOutcomesController> logger)
        {
            _db = db;
            _notifications = notifications;
            _logger = logger;
        }

        /// <summary>Motivo come nome ("OtherNoShow") o numero.</summary>
        public record NotCompletedRequest([Required] string Reason, [MaxLength(TradeOutcomeRules.MaxDetailsLength)] string? Details);

        /// <summary>Scambi accettati su cui l'utente deve ancora dire com'è andata (i più vecchi prima).</summary>
        [HttpGet("api/tradeoffers/awaiting-outcome")]
        public async Task<IActionResult> AwaitingOutcome()
        {
            var me = Me;
            var now = DateTime.UtcNow;
            var offers = await _db.TradeOffers.AsNoTracking()
                .Include(o => o.Sender).Include(o => o.Receiver)
                .Include(o => o.Items).ThenInclude(i => i.Card).ThenInclude(c => c.CardInfo)
                .Where(o => o.Status == TradeOfferStatus.Accepted
                            && ((o.SenderId == me && o.SenderConfirmedAt == null) || (o.ReceiverId == me && o.ReceiverConfirmedAt == null)))
                .ToListAsync();
            if (offers.Count == 0) return Ok(Array.Empty<object>());

            var ids = offers.Select(o => o.Id).ToList();
            var meetups = await _db.TradeMeetups.AsNoTracking()
                .Where(m => ids.Contains(m.TradeOfferId) && m.Status == MeetupStatus.Accepted)
                .Select(m => new { m.TradeOfferId, m.ScheduledAt, Both = m.SenderArrivedAt != null && m.ReceiverArrivedAt != null })
                .ToListAsync();
            // Ultimo appuntamento confermato di ogni scambio e se entrambi hanno detto "Sono arrivato"
            var lastMeetup = meetups.GroupBy(m => m.TradeOfferId)
                .ToDictionary(g => g.Key, g => g.OrderByDescending(m => m.ScheduledAt).First());

            var due = offers
                .Select(o =>
                {
                    var m = lastMeetup.GetValueOrDefault(o.Id);
                    var both = m?.Both ?? false;
                    return new { Offer = o, BothArrived = both, AskFrom = TradeOutcomeRules.AskFrom(o.ResponseDate ?? o.UpdatedAt ?? o.CreatedAt, m?.ScheduledAt, both) };
                })
                .Where(x => x.AskFrom <= now)
                .OrderBy(x => x.AskFrom)
                .Select(x =>
                {
                    var o = x.Offer;
                    var iAmSender = o.SenderId == me;
                    var other = iAmSender ? o.Receiver : o.Sender;
                    // Dal mio punto di vista: cosa ricevo e cosa do
                    var receive = o.Items.Where(i => i.Side == (iAmSender ? TradeOfferItemSide.Requested : TradeOfferItemSide.Offered));
                    var give = o.Items.Where(i => i.Side == (iAmSender ? TradeOfferItemSide.Offered : TradeOfferItemSide.Requested));
                    return new
                    {
                        tradeOfferId = o.Id,
                        otherUsername = other?.Username ?? string.Empty,
                        acceptedAt = o.ResponseDate,
                        otherConfirmed = iAmSender ? o.ReceiverConfirmedAt != null : o.SenderConfirmedAt != null,
                        // Entrambi hanno detto "Sono arrivato": il popup propone già "Sì"
                        bothArrived = x.BothArrived,
                        youReceive = receive.Select(i => i.Card?.CardInfo?.Name ?? string.Empty).ToList(),
                        youGive = give.Select(i => i.Card?.CardInfo?.Name ?? string.Empty).ToList()
                    };
                })
                .ToList();
            return Ok(due);
        }

        /// <summary>Lo scambio accettato non è avvenuto: si registra il motivo e lo scambio si chiude come non completato.</summary>
        [HttpPost("api/tradeoffers/{id:int}/not-completed")]
        public async Task<IActionResult> NotCompleted(int id, [FromBody] NotCompletedRequest request, [FromServices] ChatSafety? safety = null)
        {
            var me = Me;
            var offer = await _db.TradeOffers.Include(o => o.Sender).Include(o => o.Receiver).FirstOrDefaultAsync(o => o.Id == id);
            if (offer == null) return NotFound(new { message = "Scambio non trovato" });
            if (offer.SenderId != me && offer.ReceiverId != me) return Forbid();
            if (offer.Status != TradeOfferStatus.Accepted)
                return BadRequest(new { message = "Si può indicare solo per uno scambio accettato e non ancora concluso" });
            if (!Enum.TryParse<TradeFailureReason>(request.Reason, ignoreCase: true, out var reason) || !Enum.IsDefined(reason))
                return BadRequest(new { message = "Indica il motivo" });
            var details = request.Details?.Trim();
            if (reason == TradeFailureReason.Other && (details?.Length ?? 0) < TradeOutcomeRules.MinOtherDetailsLength)
                return BadRequest(new { message = "Spiega in poche parole cosa è successo" });

            var iAmSender = offer.SenderId == me;
            var otherId = iAmSender ? offer.ReceiverId : offer.SenderId;
            var otherConfirmed = iAmSender ? offer.ReceiverConfirmedAt != null : offer.SenderConfirmedAt != null;

            _db.TradeOutcomeReports.Add(new TradeOutcomeReport
            {
                TradeOfferId = id, UserId = me, Reason = reason,
                Details = string.IsNullOrEmpty(details) ? null : details, OtherHadConfirmed = otherConfirmed
            });
            offer.Status = TradeOfferStatus.NotCompleted;
            await _db.SaveChangesAsync();

            // Comportamento scorretto: diventa una segnalazione per i moderatori (come quelle della chat)
            if (reason == TradeFailureReason.Safety && safety != null)
            {
                try
                {
                    await safety.FlagAsync(otherId, me, null, SafetyFlagKind.UserReport,
                        $"Scambio #{id} non concluso: {details ?? "comportamento scorretto"}", involvesMinor: false, DateTime.UtcNow, blocked: false);
                }
                catch (Exception ex) { _logger.LogError(ex, "Segnalazione per lo scambio {OfferId} non registrata", id); }
            }

            var myName = iAmSender ? offer.Sender.Username : offer.Receiver.Username;
            try
            {
                await _notifications.SendAsync(otherId, NotificationType.TradeOfferRejected, "Scambio non concluso",
                    $"{myName} ha indicato che lo scambio #{id} non è avvenuto. Se non è così scrivi al supporto.", id, "TradeOffer");
            }
            catch (Exception ex) { _logger.LogWarning(ex, "Avviso di scambio non concluso non inviato"); }

            _logger.LogInformation("Scambio {OfferId} non concluso secondo {UserId}: {Reason}", id, me, reason);
            return Ok(new { status = offer.Status.ToString() });
        }

        /// <summary>Statistiche sugli esiti degli scambi accettati negli ultimi giorni (amministratori).</summary>
        [HttpGet("api/admin/trade-outcomes")]
        [Authorize(Roles = "Admin,SuperAdmin")]
        public async Task<IActionResult> Stats([FromQuery] int days = 90)
        {
            days = Math.Clamp(days, 7, 365);
            var since = DateTime.UtcNow.AddDays(-days);
            var accepted = _db.TradeOffers.AsNoTracking().Where(o => o.ResponseDate >= since &&
                (o.Status == TradeOfferStatus.Accepted || o.Status == TradeOfferStatus.Completed || o.Status == TradeOfferStatus.NotCompleted));
            var total = await accepted.CountAsync();
            var completed = await accepted.CountAsync(o => o.Status == TradeOfferStatus.Completed);
            var notCompleted = await accepted.CountAsync(o => o.Status == TradeOfferStatus.NotCompleted);
            var halfConfirmed = await accepted.CountAsync(o => o.Status == TradeOfferStatus.Accepted && (o.SenderConfirmedAt != null || o.ReceiverConfirmedAt != null));
            var reports = await _db.TradeOutcomeReports.AsNoTracking().Where(r => r.CreatedAt >= since).ToListAsync();
            return Ok(new
            {
                days,
                accepted = total,
                completed,
                notCompleted,
                awaiting = total - completed - notCompleted,
                awaitingOneConfirmation = halfConfirmed,
                completionRate = total == 0 ? 0 : Math.Round(100.0 * completed / total, 1),
                disputed = reports.Count(r => r.OtherHadConfirmed),
                byReason = Enum.GetValues<TradeFailureReason>().Select(r => new { reason = r.ToString(), count = reports.Count(x => x.Reason == r) })
            });
        }

        private int Me => int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id) ? id : 0;
    }
}
