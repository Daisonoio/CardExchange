using CardExchange.API.Services.Entitlements;
using CardExchange.API.Services.Stores;
using CardExchange.Core.Entities;
using CardExchange.Core.Rules;
using CardExchange.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace CardExchange.API.Services.Insights
{
    /// <summary>Un numero della pagina "I miei risultati". Value null = meno di 3 persone (non si mostra).</summary>
    public record InsightMetric(string Key, decimal? Value, decimal? Previous = null, string Unit = "count", bool People = false);

    public record InsightSection(string Role, string? Title, int? StoreId, InsightMetric Headline, IReadOnlyList<InsightMetric> Metrics);

    /// <summary>
    /// "I miei risultati": per ogni ruolo dell'utente i numeri del periodo e del periodo precedente, per far vedere
    /// quanto CardExchange serve al suo business. I conteggi di persone mostrati a negozi, venditori e organizzatori
    /// seguono la regola dei dati aggregati: meno di 3 non si mostra.
    /// </summary>
    public class RoleInsights
    {
        public const int MinPeople = 3;
        private readonly ApplicationDbContext _db;
        private readonly IEntitlementService _entitlements;
        private readonly StoreStatsService _storeStats;

        public RoleInsights(ApplicationDbContext db, IEntitlementService entitlements, StoreStatsService storeStats)
        {
            _db = db;
            _entitlements = entitlements;
            _storeStats = storeStats;
        }

        public static decimal? People(int n) => n >= MinPeople ? n : null;

        public async Task<IReadOnlyList<InsightSection>> ComputeAsync(int userId, int days, DateTime nowUtc, CancellationToken ct = default)
        {
            var to = nowUtc;
            var from = nowUtc.AddDays(-days);
            var prevFrom = from.AddDays(-days);
            var sections = new List<InsightSection>();

            // Stessa pagina per tutti: prima i numeri di base (scambi da collezionista), poi quelli del proprio ruolo
            sections.Add(await CollectorAsync(userId, from, to, prevFrom, ct));
            var stores = await _db.Stores.AsNoTracking().Where(s => s.OwnerId == userId && s.Status == StoreStatus.Verified).OrderBy(s => s.Id).ToListAsync(ct);
            foreach (var store in stores) sections.Add(await StoreAsync(store, from, to, prevFrom, ct));
            if (await _entitlements.HasAsync(userId, Capability.SellerShowcase)) sections.Add(await SellerAsync(userId, from, to, prevFrom, ct));
            var organizes = await _db.Events.AnyAsync(e => e.OrganizerId == userId && e.StoreId == null, ct);
            if (organizes || (stores.Count == 0 && await _entitlements.HasAsync(userId, Capability.EventExhibitors)))
                sections.Add(await OrganizerAsync(userId, from, to, prevFrom, ct));
            return sections;
        }

        // ---------------- Negozio ----------------

        private async Task<InsightSection> StoreAsync(Store store, DateTime from, DateTime to, DateTime prevFrom, CancellationToken ct)
        {
            var now = await _storeStats.ComputeAsync(store.Id, from, to, ct);
            var prev = await _storeStats.ComputeAsync(store.Id, prevFrom, from, ct);

            async Task<(int Cur, int Prev)> Both(Func<DateTime, DateTime, Task<int>> f) => (await f(from, to), await f(prevFrom, from));

            // "Completa lo scambio": carte del negozio aggiunte alle proposte e poi ritirate in cassa
            var added = await Both((a, b) => _db.TradeOfferStoreItems.CountAsync(i => i.StoreId == store.Id && i.CreatedAt >= a && i.CreatedAt < b, ct));
            var pickedFromTrades = await Both((a, b) => _db.TradeOfferStoreItems.CountAsync(i => i.StoreId == store.Id && i.Reservation != null
                && i.Reservation.Status == ReservationStatus.PickedUp && i.Reservation.ClosedAt >= a && i.Reservation.ClosedAt < b, ct));
            // Somme in memoria: SQLite (sviluppo) non somma i decimal nella query
            async Task<(decimal Cur, decimal Prev)> BothEur(Func<DateTime, DateTime, Task<List<decimal?>>> f) =>
                (Math.Round((await f(from, to)).Sum(v => v ?? 0), 2), Math.Round((await f(prevFrom, from)).Sum(v => v ?? 0), 2));
            var addedValue = await BothEur((a, b) => _db.TradeOfferStoreItems.Where(i => i.StoreId == store.Id && i.CreatedAt >= a && i.CreatedAt < b)
                .Select(i => i.PriceEur * i.Quantity).ToListAsync(ct));
            var pickedValue = await BothEur((a, b) => _db.Reservations.Where(r => r.StoreId == store.Id && r.Status == ReservationStatus.PickedUp && r.ClosedAt >= a && r.ClosedAt < b)
                .Select(r => r.PriceEur * r.Quantity).ToListAsync(ct));
            var redeemed = await Both((a, b) => _db.TraderOfferCodes.CountAsync(c => c.StoreId == store.Id && c.RedeemedAt >= a && c.RedeemedAt < b, ct));
            var redeemedValue = await BothEur((a, b) => _db.TraderOfferCodes.Where(c => c.StoreId == store.Id && c.RedeemedAt >= a && c.RedeemedAt < b)
                .Select(c => c.AmountEur).ToListAsync(ct));
            var pickups = await Both((a, b) => _db.Reservations.CountAsync(r => r.StoreId == store.Id && r.Status == ReservationStatus.PickedUp && r.ClosedAt >= a && r.ClosedAt < b, ct));
            var stamps = await Both((a, b) => _db.LoyaltyStamps.CountAsync(s => s.LoyaltyCard.StoreId == store.Id && s.CreatedAt >= a && s.CreatedAt < b, ct));
            var homeCustomers = await _db.Users.CountAsync(u => u.HomeStoreId == store.Id, ct);

            var metrics = new List<InsightMetric>
            {
                new("peopleBroughtIn", People(now.PeopleBroughtIn), People(prev.PeopleBroughtIn), People: true),
                new("tradesAtStore", now.TradesCompletedAtStore, prev.TradesCompletedAtStore),
                new("meetupsScheduled", now.MeetupsScheduled, prev.MeetupsScheduled),
                new("verifiedArrivals", People(now.VerifiedArrivals), People(prev.VerifiedArrivals), People: true),
                new("traderOfferRedeemed", redeemed.Cur, redeemed.Prev),
                new("traderOfferAmount", redeemedValue.Cur, redeemedValue.Prev, Unit: "eur"),
                new("storeCardsShown", People(now.StoreFillerShown), People(prev.StoreFillerShown), People: true),
                new("storeCardsAdded", added.Cur, added.Prev),
                new("storeCardsAddedValue", addedValue.Cur, addedValue.Prev, Unit: "eur"),
                new("storeCardsPickedUp", pickedFromTrades.Cur, pickedFromTrades.Prev),
                new("reservationsPickedUp", pickups.Cur, pickups.Prev),
                new("reservationsValue", pickedValue.Cur, pickedValue.Prev, Unit: "eur"),
                new("qrSignups", People(now.QrSignups), People(prev.QrSignups), People: true),
                new("homeCustomers", People(homeCustomers), People: true),
                new("newFollowers", People(now.NewFollowers), People(prev.NewFollowers), People: true),
                new("loyaltyStamps", stamps.Cur, stamps.Prev),
                new("eventCheckIns", People(now.EventCheckIns), People(prev.EventCheckIns), People: true),
                new("profileViews", now.ProfileViews, prev.ProfileViews),
            };
            return new InsightSection("store", store.Name, store.Id, Headline(metrics), metrics);
        }

        // ---------------- Venditore ----------------

        private async Task<InsightSection> SellerAsync(int userId, DateTime from, DateTime to, DateTime prevFrom, CancellationToken ct)
        {
            var showcaseId = await _db.SellerShowcases.Where(s => s.UserId == userId && s.StoreId == null).Select(s => (int?)s.Id).FirstOrDefaultAsync(ct);

            async Task<(int Visits, int Saved, int Contacts, int Broadcasts, int Reached, int Followers, int Trades)> Window(DateTime a, DateTime b)
            {
                var da = DateOnly.FromDateTime(a);
                var db = DateOnly.FromDateTime(b);
                var visits = showcaseId == null ? 0 : await _db.ShowcaseVisits.Where(v => v.ShowcaseId == showcaseId && v.Day >= da && v.Day < db).Select(v => v.ViewerId).Distinct().CountAsync(ct);
                var saved = await _db.FavoriteCards.Where(f => f.Card.UserId == userId && f.CreatedAt >= a && f.CreatedAt < b).Select(f => f.UserId).Distinct().CountAsync(ct);
                var contacts = await _db.Conversations.CountAsync(c => (c.User1Id == userId || c.User2Id == userId) && c.CreatedAt >= a && c.CreatedAt < b, ct);
                var broadcasts = await _db.LocationBroadcasts.Where(x => x.AuthorId == userId && x.CreatedAt >= a && x.CreatedAt < b).Select(x => x.RecipientCount).ToListAsync(ct);
                var promoReach = await _db.Promotions.Where(p => p.OwnerUserId == userId && p.CreatedAt >= a && p.CreatedAt < b).SumAsync(p => (int?)p.Reach, ct) ?? 0;
                var followers = await _db.Follows.CountAsync(f => f.FollowedUserId == userId && f.CreatedAt >= a && f.CreatedAt < b, ct);
                var trades = await CompletedTrades(userId, a, b).CountAsync(ct);
                return (visits, saved, contacts, broadcasts.Count, broadcasts.Sum() + promoReach, followers, trades);
            }

            var now = await Window(from, to);
            var prev = await Window(prevFrom, from);
            var metrics = new List<InsightMetric>
            {
                new("reached", People(now.Reached), People(prev.Reached), People: true),
                new("showcaseVisits", People(now.Visits), People(prev.Visits), People: true),
                new("savedCards", People(now.Saved), People(prev.Saved), People: true),
                new("contacts", now.Contacts, prev.Contacts),
                new("tradesCompleted", now.Trades, prev.Trades),
                new("broadcasts", now.Broadcasts, prev.Broadcasts),
                new("newFollowers", People(now.Followers), People(prev.Followers), People: true),
                new("totalFollowers", People(await _db.Follows.CountAsync(f => f.FollowedUserId == userId, ct)), People: true),
                await CompletionRateAsync(userId, ct),
            };
            return new InsightSection("seller", null, null, Headline(metrics), metrics);
        }

        // ---------------- Organizzatore ----------------

        private async Task<InsightSection> OrganizerAsync(int userId, DateTime from, DateTime to, DateTime prevFrom, CancellationToken ct)
        {
            async Task<(int Events, int Registrations, int CheckIns, int Exhibitors, int StandAlerts, int Followers)> Window(DateTime a, DateTime b)
            {
                var eventIds = await _db.Events.Where(e => e.OrganizerId == userId && e.StartDate >= a && e.StartDate < b).Select(e => e.Id).ToListAsync(ct);
                var participants = _db.EventParticipants.Where(p => eventIds.Contains(p.EventId) && p.Status != ParticipationStatus.Cancelled);
                return (
                    eventIds.Count,
                    await participants.Select(p => p.UserId).Distinct().CountAsync(ct),
                    await participants.Where(p => p.CheckedInAt != null).Select(p => p.UserId).Distinct().CountAsync(ct),
                    await _db.EventExhibitors.CountAsync(x => eventIds.Contains(x.EventId) && x.AcceptedAt != null, ct),
                    await _db.LocationBroadcasts.CountAsync(x => x.EventId != null && eventIds.Contains(x.EventId.Value) && x.ExhibitorId != null, ct),
                    await _db.Follows.CountAsync(f => f.FollowedUserId == userId && f.CreatedAt >= a && f.CreatedAt < b, ct));
            }

            var now = await Window(from, to);
            var prev = await Window(prevFrom, from);
            var metrics = new List<InsightMetric>
            {
                new("checkIns", People(now.CheckIns), People(prev.CheckIns), People: true),
                new("registrations", People(now.Registrations), People(prev.Registrations), People: true),
                new("eventsHeld", now.Events, prev.Events),
                new("exhibitors", now.Exhibitors, prev.Exhibitors),
                new("standAlerts", now.StandAlerts, prev.StandAlerts),
                new("newFollowers", People(now.Followers), People(prev.Followers), People: true),
            };
            return new InsightSection("organizer", null, null, Headline(metrics), metrics);
        }

        // ---------------- Collezionista ----------------

        private async Task<InsightSection> CollectorAsync(int userId, DateTime from, DateTime to, DateTime prevFrom, CancellationToken ct)
        {
            async Task<(int Trades, int Received, decimal ReceivedValue, int Given, int AtStores, int StoreCards)> Window(DateTime a, DateTime b)
            {
                var offers = await CompletedTrades(userId, a, b)
                    .Include(o => o.Items).ThenInclude(i => i.Card).ThenInclude(c => c.CardInfo)
                    .Include(o => o.StoreItems)
                    .AsSplitQuery()
                    .ToListAsync(ct);
                int received = 0, given = 0, storeCards = 0;
                decimal value = 0;
                foreach (var o in offers)
                {
                    var iAmSender = o.SenderId == userId;
                    foreach (var item in o.Items)
                    {
                        var mine = (item.Side == TradeOfferItemSide.Requested) == iAmSender;   // ciò che ricevo
                        if (mine)
                        {
                            received += item.Quantity;
                            value += (CardPricing.MarketValueEur(item.Card) ?? 0) * item.Quantity;
                        }
                        else given += item.Quantity;
                    }
                    if (iAmSender) storeCards += o.StoreItems.Count;
                }
                var ids = offers.Select(o => o.Id).ToList();
                var atStores = await _db.TradeMeetups.CountAsync(m => ids.Contains(m.TradeOfferId) && m.Status == MeetupStatus.Accepted && m.StoreId != null, ct);
                return (offers.Count, received, value, given, atStores, storeCards);
            }

            var now = await Window(from, to);
            var prev = await Window(prevFrom, from);
            var reputation = await _db.Users.Where(u => u.Id == userId).Select(u => new { u.ReputationScore, u.TotalReviewsReceived, u.TotalTradesCompleted }).FirstAsync(ct);
            var metrics = new List<InsightMetric>
            {
                new("tradesCompleted", now.Trades, prev.Trades),
                new("cardsReceived", now.Received, prev.Received),
                new("valueReceived", Math.Round(now.ReceivedValue, 2), Math.Round(prev.ReceivedValue, 2), Unit: "eur"),
                new("cardsGiven", now.Given, prev.Given),
                new("meetupsAtStores", now.AtStores, prev.AtStores),
                new("storeCardsBought", now.StoreCards, prev.StoreCards),
                await CompletionRateAsync(userId, ct),
                new("totalTrades", reputation.TotalTradesCompleted),
                new("rating", reputation.TotalReviewsReceived > 0 ? Math.Round(reputation.ReputationScore, 1) : null, Unit: "rating"),
            };
            return new InsightSection("collector", null, null, Headline(metrics), metrics);
        }

        // ---------------- comuni ----------------

        /// <summary>Il numero in evidenza: il primo (in ordine d'importanza) che ha qualcosa da mostrare.</summary>
        private static InsightMetric Headline(IReadOnlyList<InsightMetric> metrics) =>
            metrics.FirstOrDefault(m => m.Unit == "count" && m.Value > 0) ?? metrics[0];

        private IQueryable<TradeOffer> CompletedTrades(int userId, DateTime from, DateTime to) =>
            _db.TradeOffers.AsNoTracking().Where(o => (o.SenderId == userId || o.ReceiverId == userId)
                && o.Status == TradeOfferStatus.Completed && o.CompletedDate >= from && o.CompletedDate < to);

        /// <summary>Affidabilità: scambi accettati negli ultimi 90 giorni che si sono davvero conclusi.</summary>
        private async Task<InsightMetric> CompletionRateAsync(int userId, CancellationToken ct)
        {
            var since = DateTime.UtcNow.AddDays(-90);
            var closed = await _db.TradeOffers.AsNoTracking()
                .Where(o => (o.SenderId == userId || o.ReceiverId == userId) && o.ResponseDate >= since
                            && (o.Status == TradeOfferStatus.Completed || o.Status == TradeOfferStatus.NotCompleted))
                .Select(o => o.Status).ToListAsync(ct);
            return new InsightMetric("completionRate",
                closed.Count == 0 ? null : Math.Round(100m * closed.Count(s => s == TradeOfferStatus.Completed) / closed.Count, 0), Unit: "percent");
        }
    }
}
