using CardExchange.API.Services.Entitlements;
using CardExchange.API.Services.Moderation;
using CardExchange.Core.Entities;
using CardExchange.Core.Rules;
using CardExchange.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace CardExchange.API.Services.Trades
{
    public record StoreFillerDto(
        int StoreId, string StoreName, string StoreCity, int DistanceKm, bool IsMyHomeStore,
        int CardId, int CardInfoId, string Name, string? SetName, string? ImageUrl, string Condition, string Finish,
        decimal? PriceEur, decimal? MarketValueEur, bool AcceptsReservations);

    /// <summary>
    /// Carte dei negozi vicini per pareggiare uno scambio tra collezionisti. Solo tra privati (mai se chi riceve è
    /// a sua volta un commerciante), mai per un minorenne o chi non ha indicato l'età, mai con negozi dei due.
    /// </summary>
    public class TradeStoreFillers
    {
        private readonly ApplicationDbContext _db;
        private readonly IEntitlementService _entitlements;
        private readonly IUserBlockService _blocks;
        private readonly Stores.ReservationService _reservations;

        public TradeStoreFillers(ApplicationDbContext db, IEntitlementService entitlements, IUserBlockService blocks, Stores.ReservationService reservations)
        {
            _db = db;
            _entitlements = entitlements;
            _blocks = blocks;
            _reservations = reservations;
        }

        /// <summary>Il proponente può aggiungere carte di negozio? (adulto, verso un privato, non bloccati)</summary>
        public async Task<bool> EligibleAsync(int proposerId, int receiverId, DateTime nowUtc)
        {
            var proposer = await _db.Users.AsNoTracking().Where(u => u.Id == proposerId).Select(u => new { u.BirthDate }).FirstOrDefaultAsync();
            if (proposer == null || ChatSafetyRules.IsMinorOrUnknown(proposer.BirthDate, DateOnly.FromDateTime(nowUtc))) return false;
            // Verso un commerciante non si suggeriscono le carte di un altro negozio
            if (await _entitlements.HasAsync(receiverId, Capability.SellerShowcase) || await _entitlements.HasAsync(receiverId, Capability.FeaturedStore))
                return false;
            return !await _blocks.IsBlockedAsync(proposerId, receiverId);
        }

        public async Task<IReadOnlyList<StoreFillerDto>> SuggestAsync(int proposerId, int receiverId, decimal gapEur, IReadOnlyCollection<int> excludedCardIds, DateTime nowUtc)
        {
            if (gapEur <= 0 || !await EligibleAsync(proposerId, receiverId, nowUtc)) return Array.Empty<StoreFillerDto>();

            var me = await _db.Users.AsNoTracking().Include(u => u.Location).FirstAsync(u => u.Id == proposerId);
            if (me.Location?.Latitude == null || me.Location.Longitude == null) return Array.Empty<StoreFillerDto>();
            double myLat = (double)me.Location.Latitude.Value, myLon = (double)me.Location.Longitude.Value;
            // Negozio comodo per entrambi: distanza dal punto medio tra i due (se l'altro ha una posizione)
            var other = await _db.UserLocations.AsNoTracking().Where(l => l.UserId == receiverId && l.Latitude != null && l.Longitude != null)
                .Select(l => new { Lat = (double)l.Latitude!.Value, Lon = (double)l.Longitude!.Value }).FirstOrDefaultAsync();
            var (lat, lon) = other == null ? (myLat, myLon) : MeetupSpots.Midpoint(myLat, myLon, other.Lat, other.Lon);

            var wishlist = await _db.WishlistItems.AsNoTracking().Where(w => w.UserId == receiverId).ToListAsync();
            if (wishlist.Count == 0) return Array.Empty<StoreFillerDto>();
            var wanted = wishlist.Select(w => w.CardInfoId).Distinct().ToList();

            var blocked = await _blocks.GetBlockedUserIdsAsync(proposerId);
            var blockedByReceiver = await _blocks.GetBlockedUserIdsAsync(receiverId);
            var stores = (await _db.Stores.AsNoTracking().Where(s => s.Status == StoreStatus.Verified && s.OwnerId != proposerId && s.OwnerId != receiverId).ToListAsync())
                .Where(s => !blocked.Contains(s.OwnerId) && !blockedByReceiver.Contains(s.OwnerId))
                .Select(s => (Store: s, Km: Geo.DistanceKm(lat, lon, (double)s.Latitude, (double)s.Longitude)))
                .Where(x => x.Km <= StoreFillRules.MaxDistanceKm)
                // ...e mai troppo lontano da nessuno dei due
                .Where(x => Geo.DistanceKm(myLat, myLon, (double)x.Store.Latitude, (double)x.Store.Longitude) <= StoreFillRules.MaxDistanceKm
                            && (other == null || Geo.DistanceKm(other.Lat, other.Lon, (double)x.Store.Latitude, (double)x.Store.Longitude) <= StoreFillRules.MaxDistanceKm))
                .ToList();
            if (stores.Count == 0) return Array.Empty<StoreFillerDto>();
            var byOwner = stores.GroupBy(x => x.Store.OwnerId).ToDictionary(g => g.Key, g => g.OrderBy(x => x.Km).First());
            var owners = byOwner.Keys.ToList();

            var cards = await _db.Cards.AsNoTracking().Include(c => c.CardInfo).ThenInclude(ci => ci.CardSet)
                .Where(c => owners.Contains(c.UserId) && c.IsAvailableForTrade && c.Quantity - c.ReservedQuantity > 0
                            && wanted.Contains(c.CardInfoId) && !excludedCardIds.Contains(c.Id))
                .ToListAsync();
            var hidden = await EarlyAccess.HiddenAsync(_entitlements, proposerId, cards.Select(c => (c.Id, c.UserId, c.CreatedAt)), nowUtc);

            var candidates = new List<StoreFillRules.Candidate>();
            foreach (var card in cards.Where(c => !hidden.Contains(c.Id)))
            {
                var wish = wishlist.Where(w => w.CardInfoId == card.CardInfoId).FirstOrDefault(w => WishlistMatchRules.Satisfies(card, w));
                var value = CardPricing.MarketValueEur(card) ?? CardPricing.EffectivePriceEur(card);
                if (wish == null || value == null) continue;
                var (store, km) = byOwner[card.UserId];
                candidates.Add(new StoreFillRules.Candidate(store.Id, card.Id, value.Value, km, store.Id == me.HomeStoreId, wish.Priority));
            }

            var ranked = StoreFillRules.Rank(candidates, gapEur);
            var result = new List<StoreFillerDto>();
            foreach (var c in ranked)
            {
                var card = cards.First(x => x.Id == c.CardId);
                var store = byOwner[card.UserId].Store;
                var fromMe = Geo.DistanceKm(myLat, myLon, (double)store.Latitude, (double)store.Longitude);
                result.Add(new StoreFillerDto(
                    store.Id, store.Name, store.City, Math.Max(1, (int)Math.Round(fromMe)), c.IsHomeStore,
                    card.Id, card.CardInfoId, card.CardInfo.Name, card.CardInfo.CardSet?.Name,
                    card.CardInfo.ImageSmall ?? card.CardInfo.ImageNormal ?? card.CardInfo.ImageUrl,
                    card.Condition.ToString(), card.Finish.ToString(),
                    CardPricing.EffectivePriceEur(card), CardPricing.MarketValueEur(card),
                    await _reservations.StoreAcceptsReservationsAsync(store, nowUtc)));
            }
            return result;
        }

        /// <summary>Controlla le carte di negozio scelte e restituisce le righe da salvare, o il messaggio d'errore.</summary>
        public async Task<(List<TradeOfferStoreItem>? Items, string? Error)> BuildItemsAsync(int proposerId, int receiverId, IReadOnlyList<int> storeCardIds, DateTime nowUtc)
        {
            if (storeCardIds.Count == 0) return (new List<TradeOfferStoreItem>(), null);
            if (storeCardIds.Count > StoreFillRules.MaxStoreItemsPerOffer)
                return (null, $"Puoi aggiungere al massimo {StoreFillRules.MaxStoreItemsPerOffer} carte di negozio");
            if (!await EligibleAsync(proposerId, receiverId, nowUtc))
                return (null, "Le carte di negozio non si possono aggiungere a questa proposta");

            var items = new List<TradeOfferStoreItem>();
            foreach (var cardId in storeCardIds.Distinct())
            {
                var card = await _db.Cards.AsNoTracking().FirstOrDefaultAsync(c => c.Id == cardId);
                var store = card == null ? null : await _db.Stores.AsNoTracking()
                    .Where(s => s.OwnerId == card.UserId && s.Status == StoreStatus.Verified).OrderBy(s => s.Id).FirstOrDefaultAsync();
                if (card == null || store == null || store.OwnerId == proposerId || store.OwnerId == receiverId
                    || !card.IsAvailableForTrade || card.Quantity - card.ReservedQuantity <= 0)
                    return (null, "Una delle carte del negozio non è più disponibile");
                items.Add(new TradeOfferStoreItem { StoreId = store.Id, CardId = card.Id, Quantity = 1, PriceEur = CardPricing.EffectivePriceEur(card) });
            }
            return (items, null);
        }
    }
}
