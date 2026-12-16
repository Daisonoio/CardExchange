using System.Text.RegularExpressions;
using CardExchange.API.Services.Entitlements;
using CardExchange.Core.Entities;
using CardExchange.Core.Rules;
using CardExchange.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace CardExchange.API.Services.Stores
{
    public class ShowcaseException : Exception
    {
        public int Status { get; }
        public ShowcaseException(string message, int status = 400) : base(message) => Status = status;
    }

    public record ShowcaseCard(int Id, int CardInfoId, string Name, string? SetName, string? Number, string? ImageUrl,
        string Condition, string Finish, string? Language, decimal? PriceEur, int Available);

    /// <summary>Vetrina pubblica (senza accesso): di un negozio, con "Prenota e ritira", o di un venditore.</summary>
    public record PublicShowcase(string Kind, string Slug, string DisplayName, string? Bio,
        int? StoreId, string? StoreName, string? StoreCity, string? StoreSlug, string? SellerUsername,
        bool AcceptsReservations, bool ShowsLatest, IReadOnlyList<ShowcaseCard> Cards, int TotalAvailable);

    public record ShowcaseStats(int Days, int Views, int ReserveClicks, int? Signups, int? Reservations, int MinPeople);

    /// <summary>
    /// Vetrina del negozio: fino a 20 carte scelte dal titolare tra quelle disponibili, pubblicate in /vetrina/{slug}
    /// (link, QR, riquadro da incollare nel proprio sito). "Prenota e ritira" porta su CardExchange: chi si iscrive da lì
    /// viene attribuito al negozio, che diventa il suo negozio di casa. Le carte vendute o prenotate spariscono da sole;
    /// se nessuna delle scelte è disponibile si mostrano le ultime arrivate.
    /// </summary>
    public class StoreShowcaseService
    {
        public const int MaxFeatured = 20;
        public const int MinPeopleShown = 3;
        private static readonly Regex SlugPattern = new("^[a-z0-9](?:[a-z0-9-]{1,38})[a-z0-9]$", RegexOptions.Compiled);
        public static readonly string[] ReservedSlugs = { "admin", "api", "new", "me", "edit", "cardexchange", "embed", "prenota" };

        private readonly ApplicationDbContext _db;
        private readonly IEntitlementService _entitlements;
        private readonly ReservationService _reservations;

        public StoreShowcaseService(ApplicationDbContext db, IEntitlementService entitlements, ReservationService reservations)
        {
            _db = db;
            _entitlements = entitlements;
            _reservations = reservations;
        }

        public static List<int> ParseIds(string? s) =>
            (s ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries).Select(x => int.TryParse(x, out var i) ? i : 0).Where(i => i > 0).ToList();

        public static string SuggestSlug(string name)
        {
            var s = Slugs.From(name);
            if (s.Length < 3) s = $"negozio-{s}".Trim('-');
            return s.Length > 40 ? s[..40].Trim('-') : s;
        }

        private IQueryable<Card> Available(int ownerId) =>
            _db.Cards.Where(c => c.UserId == ownerId && c.IsAvailableForTrade && c.Quantity > c.ReservedQuantity);

        private static ShowcaseCard ToCard(Card c) => new(c.Id, c.CardInfoId, c.CardInfo.Name, c.CardInfo.CardSet?.Name, c.CardInfo.CardNumber,
            c.CardInfo.ImageSmall ?? c.CardInfo.PokemonImageSmall ?? c.CardInfo.YuGiOhImageSmall ?? c.CardInfo.OnePieceImageSmall ?? c.CardInfo.ImageNormal ?? c.CardInfo.ImageUrl,
            c.Condition.ToString(), c.Finish.ToString(), c.Language, CardPricing.EffectivePriceEur(c), c.Quantity - c.ReservedQuantity);

        private async Task<Store> OwnedStoreAsync(int storeId, int ownerId)
        {
            var store = await _db.Stores.AsNoTracking().FirstOrDefaultAsync(s => s.Id == storeId) ?? throw new ShowcaseException("Negozio non trovato", 404);
            if (store.OwnerId != ownerId) throw new ShowcaseException("Solo il titolare gestisce la vetrina del negozio", 403);
            if (store.Status != StoreStatus.Verified || !await _entitlements.HasAsync(store.OwnerId, Capability.Reservations))
                throw new ShowcaseException("La vetrina è disponibile per i negozi verificati che accettano prenotazioni");
            return store;
        }

        /// <summary>Per il titolare: la vetrina (o una proposta di partenza) e le carte disponibili tra cui scegliere.</summary>
        public async Task<(SellerShowcase? Showcase, string Slug, string DisplayName, List<int> FeaturedIds, List<ShowcaseCard> Cards)> ForOwnerAsync(int storeId, int ownerId)
        {
            var store = await OwnedStoreAsync(storeId, ownerId);
            var showcase = await _db.SellerShowcases.AsNoTracking().FirstOrDefaultAsync(s => s.StoreId == storeId);
            var cards = await Available(store.OwnerId).Include(c => c.CardInfo).ThenInclude(ci => ci.CardSet)
                .OrderByDescending(c => c.CreatedAt).Take(500).ToListAsync();
            return (showcase, showcase?.Slug ?? SuggestSlug(store.Slug ?? store.Name), showcase?.DisplayName ?? store.Name,
                ParseIds(showcase?.FeaturedCardIds), cards.Select(ToCard).ToList());
        }

        public async Task<SellerShowcase> SaveAsync(int storeId, int ownerId, string? slugInput, string? displayName, string? bioInput, IReadOnlyList<int>? featured)
        {
            var store = await OwnedStoreAsync(storeId, ownerId);
            var slug = (slugInput ?? "").Trim().ToLowerInvariant();
            if (!SlugPattern.IsMatch(slug) || ReservedSlugs.Contains(slug))
                throw new ShowcaseException("Indirizzo non valido: da 3 a 40 caratteri, solo lettere minuscole, numeri e trattini");
            var name = (displayName ?? "").Trim();
            if (name.Length is < 2 or > 60) throw new ShowcaseException("Il nome della vetrina deve avere da 2 a 60 caratteri");
            var bio = string.IsNullOrWhiteSpace(bioInput) ? null : bioInput.Trim();
            if (bio?.Length > 500) throw new ShowcaseException("La descrizione può avere al massimo 500 caratteri");
            // Stesse regole delle promozioni: niente link, contatti o pagamenti fuori dall'app
            if (PromotionRules.Review(name, bio) is { } reason) throw new ShowcaseException(reason);

            var showcase = await _db.SellerShowcases.FirstOrDefaultAsync(s => s.StoreId == storeId);
            if (await _db.SellerShowcases.AnyAsync(s => s.Slug == slug && (showcase == null || s.Id != showcase.Id)))
                throw new ShowcaseException("Questo indirizzo è già usato da un'altra vetrina", 409);

            var wanted = (featured ?? Array.Empty<int>()).Distinct().ToList();
            if (wanted.Count > MaxFeatured) throw new ShowcaseException($"Puoi mettere in vetrina al massimo {MaxFeatured} carte");
            var owned = await _db.Cards.Where(c => c.UserId == store.OwnerId && wanted.Contains(c.Id)).Select(c => c.Id).ToListAsync();
            var ids = wanted.Where(owned.Contains).ToList();

            if (showcase == null)
            {
                showcase = new SellerShowcase { UserId = store.OwnerId, StoreId = storeId };
                _db.SellerShowcases.Add(showcase);
            }
            showcase.Slug = slug;
            showcase.DisplayName = name;
            showcase.Bio = bio;
            showcase.FeaturedCardIds = ids.Count == 0 ? null : string.Join(',', ids);
            showcase.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
            return showcase;
        }

        /// <summary>
        /// Vetrina pubblica, senza accesso. Per un negozio: le carte scelte ancora disponibili (o le ultime arrivate);
        /// per un venditore: le sue carte in evidenza. Null se non esiste o non è più attiva.
        /// </summary>
        public async Task<(PublicShowcase View, int ShowcaseId)?> PublicAsync(string slug, DateTime nowUtc)
        {
            var s = await _db.SellerShowcases.AsNoTracking().Include(x => x.User).Include(x => x.Store)
                .FirstOrDefaultAsync(x => x.Slug == slug.ToLower());
            if (s == null || !s.User.IsActive) return null;

            if (s.StoreId != null)
            {
                var store = s.Store!;
                if (store.Status != StoreStatus.Verified || !await _entitlements.HasAsync(store.OwnerId, Capability.Reservations)) return null;
                var available = Available(store.OwnerId);
                var total = await available.CountAsync();
                var ids = ParseIds(s.FeaturedCardIds);
                var chosen = await available.Where(c => ids.Contains(c.Id)).Include(c => c.CardInfo).ThenInclude(ci => ci.CardSet).ToListAsync();
                var cards = ids.Select(id => chosen.FirstOrDefault(c => c.Id == id)).Where(c => c != null).Select(c => c!).ToList();
                var latest = cards.Count == 0;
                if (latest)
                    cards = await available.Include(c => c.CardInfo).ThenInclude(ci => ci.CardSet)
                        .OrderByDescending(c => c.CreatedAt).Take(MaxFeatured).ToListAsync();
                // Accesso anticipato (piani accesi): le carte appena arrivate le vede prima chi ha il diritto. Con i piani spenti
                // ce l'hanno tutti gli iscritti, quindi anche i visitatori della vetrina vedono subito tutte le carte scelte.
                if (_entitlements.PaidPlans)
                {
                    var hidden = await EarlyAccess.HiddenAsync(_entitlements, null, cards.Select(c => (c.Id, c.UserId, c.CreatedAt)), nowUtc);
                    cards = cards.Where(c => !hidden.Contains(c.Id)).ToList();
                }
                var accepts = await _reservations.StoreAcceptsReservationsAsync(store, nowUtc);
                return (new PublicShowcase("store", s.Slug, s.DisplayName, s.Bio, store.Id, store.Name, store.City, store.Slug, null,
                    accepts, latest, cards.Select(ToCard).ToList(), total), s.Id);
            }

            if (!await _entitlements.HasAsync(s.UserId, Capability.SellerShowcase)) return null;
            var sellerIds = ParseIds(s.FeaturedCardIds);
            var sellerCards = await Available(s.UserId).Where(c => sellerIds.Contains(c.Id))
                .Include(c => c.CardInfo).ThenInclude(ci => ci.CardSet).ToListAsync();
            var ordered = sellerIds.Select(id => sellerCards.FirstOrDefault(c => c.Id == id)).Where(c => c != null).Select(c => ToCard(c!)).ToList();
            return (new PublicShowcase("seller", s.Slug, s.DisplayName, s.Bio, null, null, null, null, s.User.Username,
                false, false, ordered, await Available(s.UserId).CountAsync()), s.Id);
        }

        /// <summary>Conta una visualizzazione o un clic su "Prenota" (per giorno, senza sapere chi).</summary>
        public async Task RecordAsync(int showcaseId, bool view, bool click, DateTime nowUtc)
        {
            var day = DateOnly.FromDateTime(TimeZones.ToLocal(nowUtc, null));
            var stat = await _db.ShowcaseDailyStats.FirstOrDefaultAsync(x => x.ShowcaseId == showcaseId && x.Day == day);
            if (stat == null)
            {
                stat = new ShowcaseDailyStat { ShowcaseId = showcaseId, Day = day };
                _db.ShowcaseDailyStats.Add(stat);
            }
            if (view) stat.Views++;
            if (click) stat.ReserveClicks++;
            try
            {
                await _db.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                // Due richieste nello stesso istante: si perde al massimo un conteggio
                _db.ChangeTracker.Clear();
            }
        }

        /// <summary>
        /// Risultati della vetrina negli ultimi giorni: visualizzazioni e clic (non sono persone), iscritti arrivati dalla
        /// vetrina e prenotazioni partite dalla vetrina (persone: si mostrano da 3 in su).
        /// </summary>
        public async Task<ShowcaseStats> StatsAsync(int storeId, int ownerId, DateTime nowUtc, int days = 30)
        {
            await OwnedStoreAsync(storeId, ownerId);
            var showcaseId = await _db.SellerShowcases.Where(s => s.StoreId == storeId).Select(s => (int?)s.Id).FirstOrDefaultAsync();
            var since = nowUtc.AddDays(-days);
            var sinceDay = DateOnly.FromDateTime(TimeZones.ToLocal(since, null));
            var stats = showcaseId == null ? new List<ShowcaseDailyStat>()
                : await _db.ShowcaseDailyStats.AsNoTracking().Where(x => x.ShowcaseId == showcaseId && x.Day >= sinceDay).ToListAsync();
            var signups = await _db.StoreAttributions.CountAsync(a => a.StoreId == storeId && a.Source == AttributionSource.Showcase && a.CreatedAt >= since);
            var reservationPeople = await _db.Reservations.IgnoreQueryFilters()
                .Where(r => r.StoreId == storeId && r.FromShowcase && r.CreatedAt >= since).Select(r => r.UserId).Distinct().CountAsync();
            var reservations = await _db.Reservations.IgnoreQueryFilters().CountAsync(r => r.StoreId == storeId && r.FromShowcase && r.CreatedAt >= since);
            return new ShowcaseStats(days, stats.Sum(x => x.Views), stats.Sum(x => x.ReserveClicks),
                signups >= MinPeopleShown ? signups : null,
                reservationPeople >= MinPeopleShown ? reservations : null, MinPeopleShown);
        }
    }
}
