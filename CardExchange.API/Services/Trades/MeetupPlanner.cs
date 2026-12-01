using CardExchange.API.Controllers;
using CardExchange.API.Services.Moderation;
using CardExchange.Core.Entities;
using CardExchange.Core.Rules;
using CardExchange.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace CardExchange.API.Services.Trades
{
    /// <summary>
    /// Prepara un appuntamento per uno scambio (luogo, orario, controlli di sicurezza) senza salvarlo:
    /// lo usano la proposta di appuntamento e l'accettazione dello scambio, che ora richiede luogo e data.
    /// </summary>
    public class MeetupPlanner
    {
        public static readonly TimeSpan MinLeadTime = TimeSpan.FromMinutes(30);
        public static readonly TimeSpan MaxHorizon = TimeSpan.FromDays(60);

        private readonly ApplicationDbContext _db;
        public MeetupPlanner(ApplicationDbContext db) => _db = db;

        public record Result(TradeMeetup? Meetup, string? Error, string? Code = null);

        /// <summary>Controlla la proposta e restituisce l'appuntamento da salvare (non ancora aggiunto al contesto).</summary>
        public async Task<Result> BuildAsync(TradeOffer offer, int userId, MeetupsController.ProposeMeetupRequest request, DateTime nowUtc, ChatSafety? safety)
        {
            var otherId = userId == offer.SenderId ? offer.ReceiverId : offer.SenderId;
            var scheduledUtc = request.ScheduledAt.UtcDateTime;
            if (scheduledUtc < nowUtc + MinLeadTime) return new(null, "Scegli un orario ad almeno 30 minuti da adesso");
            if (scheduledUtc > nowUtc + MaxHorizon) return new(null, "Scegli una data entro i prossimi 60 giorni");

            string? name = request.LocationName, address = request.Address;
            decimal? lat = request.Latitude, lon = request.Longitude;

            // Negozio come punto di scambio: luogo e posizione vengono dalla sua scheda
            Store? store = null;
            if (request.StoreId.HasValue)
            {
                store = await _db.Stores.AsNoTracking().FirstOrDefaultAsync(s => s.Id == request.StoreId.Value && s.Status == StoreStatus.Verified);
                if (store == null) return new(null, "Il negozio scelto non è disponibile");
                (name, address, lat, lon) = (store.Name, $"{store.Address}, {store.City}", store.Latitude, store.Longitude);
            }
            // Bancarella con "Sono qui" attivo di uno dei due: luogo e posizione dall'avviso, orario mentre è lì
            else if (request.BroadcastId.HasValue)
            {
                var stall = await LiveStallAsync(userId, otherId, nowUtc);
                if (stall == null || stall.Id != request.BroadcastId.Value)
                    return new(null, "La bancarella non è più disponibile: scegli un altro luogo");
                if (!MeetupSpots.WithinStall(scheduledUtc, stall.StartsAt, stall.EndsAt))
                {
                    var tz = userId == offer.SenderId ? offer.Sender?.TimeZone : offer.Receiver?.TimeZone;
                    return new(null, $"La bancarella c'è fino alle {TimeZones.FormatTime(stall.EndsAt, tz)}: scegli un orario entro quell'ora");
                }
                (name, address, lat, lon) = (string.IsNullOrWhiteSpace(stall.SpotDetail) ? stall.PlaceName : $"{stall.PlaceName} · {stall.SpotDetail}", null, stall.Latitude, stall.Longitude);
            }
            if (string.IsNullOrWhiteSpace(name)) return new(null, "Indica il luogo dell'incontro");

            // Sicurezza: con un minorenne solo negozi partner e di giorno; note senza contatti, link o contenuti illegali
            if (safety != null)
            {
                var meetCheck = await safety.CheckMeetupAsync(userId, otherId, store?.Id, scheduledUtc);
                if (!meetCheck.Allowed) return new(null, meetCheck.Message, meetCheck.Code);
                var textCheck = await safety.CheckTextAsync(userId, otherId, $"{name} {request.Notes}", nowUtc);
                if (!textCheck.Allowed) return new(null, textCheck.Message, textCheck.Code);
            }

            return new(new TradeMeetup
            {
                TradeOfferId = offer.Id,
                ProposedById = userId,
                ScheduledAt = scheduledUtc,
                LocationName = name.Trim(),
                Address = address?.Trim(),
                Latitude = lat,
                Longitude = lon,
                Notes = request.Notes?.Trim(),
                StoreId = store?.Id
            }, null);
        }

        /// <summary>
        /// "Sono qui" attivo di uno dei due partecipanti (il più recente), utilizzabile come punto d'incontro.
        /// Mai se nello scambio c'è un minorenne o chi non ha indicato l'età: per loro solo negozi partner.
        /// </summary>
        public async Task<LocationBroadcast?> LiveStallAsync(int userId, int otherId, DateTime nowUtc)
        {
            var today = DateOnly.FromDateTime(nowUtc);
            var births = await _db.Users.AsNoTracking().Where(u => u.Id == userId || u.Id == otherId).Select(u => u.BirthDate).ToListAsync();
            if (births.Count < 2 || births.Any(b => ChatSafetyRules.IsMinorOrUnknown(b, today))) return null;

            var candidates = await _db.LocationBroadcasts.AsNoTracking()
                .Include(b => b.Author)
                .Where(b => (b.AuthorId == userId || b.AuthorId == otherId) && b.EndedAt == null && b.EndsAt > nowUtc)
                .OrderByDescending(b => b.StartsAt)
                .ToListAsync();
            return candidates.FirstOrDefault(b => MeetupSpots.StallAvailable(b.StartsAt, b.EndsAt, b.EndedAt, nowUtc, MinLeadTime));
        }
    }
}
