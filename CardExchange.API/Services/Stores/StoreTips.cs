using CardExchange.API.Services.Entitlements;
using CardExchange.Core.Entities;
using CardExchange.Core.Rules;
using CardExchange.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace CardExchange.API.Services.Stores
{
    /// <summary>Consiglio per il titolare: una funzione utile adesso, con il motivo in numeri. RefType decide dove porta la notifica.</summary>
    public record StoreTip(string Key, string Title, string Body, string Path, string RefType, int Priority);

    /// <summary>
    /// Suggerimenti al momento giusto per i negozi: guardano i dati del negozio (carte, richieste dei clienti, scambi, eventi,
    /// visite alla scheda) e propongono la funzione che serve, con un numero vero. Si vedono nella scheda del titolare
    /// (uno alla volta), arrivano come notifica al massimo una volta a settimana (lo stesso consiglio al massimo ogni 30 giorni)
    /// e uno chiude il riepilogo mensile. I numeri di persone seguono la regola dei 3 utenti.
    /// </summary>
    public class StoreTips
    {
        public const int MinPeople = 3;
        public const int ShowcaseCards = 10;
        public static readonly TimeSpan NotifyEvery = TimeSpan.FromDays(7);
        public static readonly TimeSpan SameTipEvery = TimeSpan.FromDays(30);

        private readonly ApplicationDbContext _db;
        private readonly IEntitlementService _entitlements;
        private readonly StoreCardRequestService _requests;
        private readonly INotificationService _notifications;
        private readonly ILogger<StoreTips> _logger;

        public StoreTips(ApplicationDbContext db, IEntitlementService entitlements, StoreCardRequestService requests,
            INotificationService notifications, ILogger<StoreTips> logger)
        {
            _db = db;
            _entitlements = entitlements;
            _requests = requests;
            _notifications = notifications;
            _logger = logger;
        }

        /// <summary>Consigli validi adesso per il negozio, dal più utile.</summary>
        public async Task<List<StoreTip>> ForStoreAsync(Store store, DateTime nowUtc, CancellationToken ct = default)
        {
            var tips = new List<StoreTip>();
            if (store.Status != StoreStatus.Verified) return tips;
            var id = store.Id;
            var since = nowUtc.AddDays(-30);
            var reservations = await _entitlements.HasAsync(store.OwnerId, Capability.Reservations);

            // 1. Carte chieste dai clienti con "Avvisami quando arriva"
            var (demand, _, _) = await _requests.DemandAsync(id, nowUtc);
            if (demand.Count > 0)
            {
                var top = demand[0];
                tips.Add(new StoreTip("requests", $"{top.People} persone aspettano {top.Name}",
                    "Caricala tra le carte disponibili: le avvisiamo noi appena c'è, e vengono a prenderla da te.",
                    $"/stores/{id}/demand", "StoreDemand", 10));
            }

            var available = await _db.Cards.CountAsync(c => c.UserId == store.OwnerId && c.IsAvailableForTrade && c.Quantity > c.ReservedQuantity, ct);
            var viewers = await _db.StoreActivities.Where(a => a.StoreId == id && a.Type == StoreActivityType.ProfileView && a.OccurredAt >= since && a.UserId != null)
                .Select(a => a.UserId).Distinct().CountAsync(ct);
            var viewersText = viewers >= MinPeople ? $" Nell'ultimo mese {viewers} persone hanno visto la tua scheda." : "";

            // 2. Vetrina: con un sito o con abbastanza carte, e nessuna vetrina
            if (reservations && !await _db.SellerShowcases.AnyAsync(s => s.StoreId == id, ct)
                && (!string.IsNullOrWhiteSpace(store.Website) || available >= ShowcaseCards))
            {
                tips.Add(!string.IsNullOrWhiteSpace(store.Website)
                    ? new StoreTip("showcase", "Porta sul tuo sito le carte che hai",
                        "Crea la vetrina e incollala nel tuo sito: chi lo visita prenota le carte e le ritira da te." + viewersText,
                        $"/stores/{id}/vetrina", "StoreShowcase", 8)
                    : new StoreTip("showcase", "Metti le tue carte in vetrina",
                        $"Hai {available} carte disponibili: scegline fino a 20 da mostrare su Instagram e WhatsApp, chi le vede le prenota da te." + viewersText,
                        $"/stores/{id}/vetrina", "StoreShowcase", 7));
            }

            // 3. Offerta per chi scambia: scambi in negozio ma nessuna offerta
            var meetups = await _db.TradeMeetups.CountAsync(m => m.StoreId == id && m.Status == MeetupStatus.Accepted && m.ScheduledAt >= since && m.ScheduledAt < nowUtc, ct);
            if (reservations && meetups >= MinPeople && !(store.TraderOfferActive && !string.IsNullOrWhiteSpace(store.TraderOffer)))
                tips.Add(new StoreTip("offer", $"Nell'ultimo mese {meetups} scambi si sono fissati da te",
                    "Offri uno sconto a chi viene a scambiare: è il modo più semplice per trasformare la visita in un acquisto.",
                    $"/stores/{id}/reservations#offerta", "StoreReservations", 6));

            // 4. Tavoli: organizza eventi ma non ha indicato i tavoli
            if (reservations && await _db.Events.AnyAsync(e => e.StoreId == id, ct) && !await _db.PlayTables.AnyAsync(t => t.StoreId == id && t.IsActive, ct))
                tips.Add(new StoreTip("tables", "Organizzi eventi: indica i tavoli da gioco",
                    "Tra un torneo e l'altro i clienti prenotano i tavoli da soli e si uniscono alle partite con posti liberi.",
                    $"/stores/{id}/tables", "StoreTables", 4));

            // 5. Poche carte disponibili
            if (available is > 0 and < 20)
                tips.Add(new StoreTip("cards", $"Hai {available} carte disponibili",
                    "Con almeno 20 carte compari più spesso nelle ricerche della zona e nei suggerimenti per completare gli scambi.",
                    "/collection", "StoreCollection", 2));

            return tips.OrderByDescending(t => t.Priority).ToList();
        }

        /// <summary>Il consiglio del mese per il riepilogo mensile (null se non ce ne sono).</summary>
        public async Task<StoreTip?> TopAsync(Store store, DateTime nowUtc, CancellationToken ct = default) =>
            (await ForStoreAsync(store, nowUtc, ct)).FirstOrDefault();

        /// <summary>
        /// Notifiche dei consigli: a ogni negozio al massimo una a settimana, mai lo stesso consiglio entro 30 giorni.
        /// Restituisce quante ne sono partite.
        /// </summary>
        public async Task<int> NotifyAsync(DateTime nowUtc, CancellationToken ct = default)
        {
            var stores = await _db.Stores.AsNoTracking().Where(s => s.Status == StoreStatus.Verified).ToListAsync(ct);
            var sent = 0;
            foreach (var store in stores)
            {
                var history = await _db.StoreTipsSent.AsNoTracking().Where(t => t.StoreId == store.Id && t.SentAt >= nowUtc - SameTipEvery).ToListAsync(ct);
                if (history.Any(t => t.SentAt >= nowUtc - NotifyEvery)) continue;
                var tip = (await ForStoreAsync(store, nowUtc, ct)).FirstOrDefault(t => history.All(h => h.TipKey != t.Key));
                if (tip == null) continue;
                _db.StoreTipsSent.Add(new StoreTipSent { StoreId = store.Id, TipKey = tip.Key, SentAt = nowUtc });
                await _db.SaveChangesAsync(ct);
                try
                {
                    await _notifications.SendAsync(store.OwnerId, NotificationType.StoreActivity, tip.Title, tip.Body,
                        store.Id, tip.RefType);
                    sent++;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Consiglio per il negozio {StoreId} non inviato", store.Id);
                }
            }
            return sent;
        }
    }
}
