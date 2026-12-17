using System.Security.Claims;
using CardExchange.Core.Entities;
using CardExchange.Core.Rules;
using CardExchange.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CardExchange.API.Controllers
{
    /// <summary>
    /// Riepilogo per il titolare nella scheda del negozio: cosa c'è da fare oggi (ordini, ritiri da chiudere, tavoli e incontri)
    /// e a che punto è l'avvio (scheda, QR, carte, offerta, vetrina, tavoli, eventi). Solo conteggi del proprio negozio.
    /// </summary>
    [ApiController]
    [Authorize]
    public class StoreDashboardController : ControllerBase
    {
        /// <summary>Carte disponibili da caricare per considerare avviato il catalogo del negozio.</summary>
        public const int StarterCards = 20;

        private readonly ApplicationDbContext _context;

        public StoreDashboardController(ApplicationDbContext context) => _context = context;

        [HttpGet("api/stores/{id:int}/dashboard")]
        [CardExchange.API.Services.Metrics.TrackFeature("store.dashboard")]
        public async Task<IActionResult> Get(int id, [FromServices] CardExchange.API.Services.Stores.StoreTips? tips = null)
        {
            var store = await _context.Stores.AsNoTracking().FirstOrDefaultAsync(s => s.Id == id);
            if (store == null) return NotFound(new { message = "Negozio non trovato" });
            var me = int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var uid) ? uid : 0;
            if (store.OwnerId != me) return Forbid();

            var now = DateTime.UtcNow;
            var localToday = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(now, TimeZones.Italy));
            var dayStart = TimeZoneInfo.ConvertTimeToUtc(localToday.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified), TimeZones.Italy);
            var dayEnd = TimeZoneInfo.ConvertTimeToUtc(localToday.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified), TimeZones.Italy);

            var reservations = _context.Reservations.AsNoTracking().Where(r => r.StoreId == id);
            var today = new
            {
                // Prenotazioni da accettare (il cliente aspetta la conferma)
                reservationsToConfirm = await reservations.CountAsync(r => r.Status == ReservationStatus.Pending),
                // Confermate e da preparare per il ritiro
                reservationsToPrepare = await reservations.CountAsync(r => r.Status == ReservationStatus.Confirmed && r.ExpiresAt > now),
                // Tempo di ritiro scaduto: dire se la carta è stata ritirata
                reservationsToClose = await reservations.CountAsync(r => r.Status == ReservationStatus.Confirmed && r.ExpiresAt <= now),
                tableBookingsToday = await _context.TableBookings.AsNoTracking()
                    .CountAsync(b => b.StoreId == id && b.Status == TableBookingStatus.Active && b.StartsAt < dayEnd && b.EndsAt > now),
                meetupsToday = await _context.TradeMeetups.AsNoTracking()
                    .CountAsync(m => m.StoreId == id && m.Status == MeetupStatus.Accepted && m.ScheduledAt >= now.AddHours(-1) && m.ScheduledAt < dayEnd),
                meetupsNext7Days = await _context.TradeMeetups.AsNoTracking()
                    .CountAsync(m => m.StoreId == id && m.Status == MeetupStatus.Accepted && m.ScheduledAt > now && m.ScheduledAt < now.AddDays(7))
            };

            var availableCards = await _context.Cards.AsNoTracking()
                .CountAsync(c => c.UserId == store.OwnerId && c.IsAvailableForTrade && c.Quantity > c.ReservedQuantity);
            var setup = new
            {
                profileComplete = !string.IsNullOrWhiteSpace(store.Description) && !string.IsNullOrWhiteSpace(store.OpeningHours)
                    && !string.IsNullOrWhiteSpace(store.Phone),
                qrCustomers = await _context.StoreAttributions.AsNoTracking().CountAsync(a => a.StoreId == id),
                availableCards,
                starterCards = StarterCards,
                traderOffer = store.TraderOfferActive && !string.IsNullOrWhiteSpace(store.TraderOffer),
                showcase = await _context.SellerShowcases.AsNoTracking().AnyAsync(s => s.StoreId == id),
                tables = await _context.PlayTables.AsNoTracking().AnyAsync(t => t.StoreId == id && t.IsActive),
                events = await _context.Events.AsNoTracking().AnyAsync(e => e.StoreId == id),
                hasWebsite = !string.IsNullOrWhiteSpace(store.Website)
            };
            var advice = tips == null ? new List<CardExchange.API.Services.Stores.StoreTip>() : await tips.ForStoreAsync(store, now);
            return Ok(new { today, setup, tips = advice.Take(3).Select(t => new { t.Key, t.Title, t.Body, t.Path }) });
        }
    }
}
