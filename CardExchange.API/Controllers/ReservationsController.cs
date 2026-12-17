using System.Security.Claims;
using CardExchange.API.Services.Stores;
using CardExchange.Core.Entities;
using CardExchange.Core.Rules;
using CardExchange.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CardExchange.API.Controllers
{
    /// <summary>"Prenota e ritira": carte del negozio, prenotazioni dell'utente e del negozio.</summary>
    [ApiController]
    [Authorize]
    public class ReservationsController : ControllerBase
    {
        private readonly ApplicationDbContext _context;
        private readonly ReservationService _reservations;

        public ReservationsController(ApplicationDbContext context, ReservationService reservations)
        {
            _context = context;
            _reservations = reservations;
        }

        public record CreateReservationRequest(int CardId, int Quantity = 1, bool FromShowcase = false);
        public record PickupRequest(string Code);
        public record CloseRequest(bool PickedUp);
        public record PriceRequest(decimal? PriceEur);

        /// <summary>
        /// Carte disponibili del negozio (quelle in vendita o scambio del proprietario), con la quantità prenotabile.
        /// Per chi ha fatto l'accesso: quante e quali sono nella sua wishlist (stessi criteri della wishlist);
        /// con wanted=true solo quelle.
        /// </summary>
        [HttpGet("api/stores/{storeId:int}/cards")]
        [AllowAnonymous]
        public async Task<IActionResult> StoreCards(int storeId, [FromQuery] string? q, [FromQuery] int? gameId, [FromQuery] int page = 1, [FromQuery] int pageSize = 30, [FromQuery] bool wanted = false, [FromQuery] int? cardId = null)
        {
            var store = await _context.Stores.AsNoTracking().FirstOrDefaultAsync(s => s.Id == storeId && s.Status == StoreStatus.Verified);
            if (store == null) return NotFound(new { message = "Negozio non trovato" });
            pageSize = Math.Clamp(pageSize, 1, 60);
            page = Math.Max(1, page);
            var available = _context.Cards.AsNoTracking()
                .Where(c => c.UserId == store.OwnerId && c.IsAvailableForTrade && c.Quantity - c.ReservedQuantity > 0);
            var viewer = CurrentUserId();

            // Carte del negozio nella wishlist di chi guarda (stessi criteri: condizione, lingua, finitura, prezzo massimo)
            var wishlist = viewer == 0 || viewer == store.OwnerId ? new List<WishlistItem>()
                : await _context.WishlistItems.AsNoTracking().Where(w => w.UserId == viewer).ToListAsync();
            var wantedInfoIds = wishlist.Select(w => w.CardInfoId).ToHashSet();
            var wantedIds = new HashSet<int>();
            if (wantedInfoIds.Count > 0)
            {
                var candidates = await available.Where(c => wantedInfoIds.Contains(c.CardInfoId)).Include(c => c.CardInfo).ToListAsync();
                foreach (var c in candidates)
                    if (wishlist.Any(w => w.CardInfoId == c.CardInfoId && WishlistMatchRules.Satisfies(c, w))) wantedIds.Add(c.Id);
            }

            var query = available;
            if (wanted) query = query.Where(c => wantedIds.Contains(c.Id));
            if (!string.IsNullOrWhiteSpace(q)) query = query.Where(c => c.CardInfo.Name.ToLower().Contains(q.Trim().ToLower()));
            if (gameId.HasValue) query = query.Where(c => c.CardInfo.CardSet.GameId == gameId.Value);
            if (cardId.HasValue) query = query.Where(c => c.Id == cardId.Value);
            var total = await query.CountAsync();
            var cards = await query.Include(c => c.CardInfo).ThenInclude(ci => ci.CardSet)
                .OrderBy(c => c.CardInfo.Name).ThenBy(c => c.Id)
                .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
            var acceptsReservations = await _reservations.StoreAcceptsReservationsAsync(store, DateTime.UtcNow);
            var hidden = await CardExchange.API.Services.Entitlements.EarlyAccess.HiddenAsync(
                this.HttpContext.RequestServices.GetRequiredService<CardExchange.API.Services.Entitlements.IEntitlementService>(),
                viewer == 0 ? null : viewer, cards.Select(c => (c.Id, c.UserId, c.CreatedAt)), DateTime.UtcNow);
            cards = cards.Where(c => !hidden.Contains(c.Id)).ToList();
            return Ok(new
            {
                total,
                page,
                pageSize,
                acceptsReservations,
                // Tutte le carte disponibili e quante sono nella wishlist di chi guarda (senza filtri di ricerca)
                allCount = await available.CountAsync(),
                wantedCount = wantedIds.Count,
                items = cards.Select(c => new
                {
                    c.Id,
                    c.CardInfoId,
                    name = c.CardInfo.Name,
                    setName = c.CardInfo.CardSet?.Name,
                    imageUrl = c.CardInfo.ImageSmall ?? c.CardInfo.ImageNormal ?? c.CardInfo.ImageUrl,
                    condition = c.Condition.ToString(),
                    finish = c.Finish.ToString(),
                    c.Language,
                    available = c.Quantity - c.ReservedQuantity,
                    priceEur = CardPricing.EffectivePriceEur(c),
                    inMyWishlist = wantedIds.Contains(c.Id)
                })
            });
        }

        [HttpPost("api/stores/{storeId:int}/reservations")]
        [CardExchange.API.Services.Metrics.TrackFeature("reservation.create")]
        public async Task<IActionResult> Create(int storeId, [FromBody] CreateReservationRequest request)
        {
            try
            {
                var r = await _reservations.CreateAsync(storeId, CurrentUserId(), request.CardId, request.Quantity, DateTime.UtcNow);
                if (request.FromShowcase)
                {
                    // Partita dalla vetrina del negozio: serve alle statistiche della vetrina
                    var saved = await _context.Reservations.FirstAsync(x => x.Id == r.Id);
                    saved.FromShowcase = true;
                    await _context.SaveChangesAsync();
                }
                this.StoreActivity()?.Record(storeId, StoreActivityType.ReservationCreated, r.UserId, r.Id);
                return Ok(await ToDtoAsync(r.Id));
            }
            catch (ReservationException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        [HttpGet("api/reservations/mine")]
        public async Task<IActionResult> Mine()
        {
            var me = CurrentUserId();
            var since = DateTime.UtcNow.AddDays(-30);
            var ids = await _context.Reservations.AsNoTracking()
                .Where(r => r.UserId == me && (ReservationService.ActiveStatuses.Contains(r.Status) || r.ClosedAt >= since))
                .OrderByDescending(r => r.CreatedAt).Select(r => r.Id).Take(50).ToListAsync();
            return Ok(await ToDtosAsync(ids, includeUser: false));
        }

        /// <summary>Prenotazioni del negozio: attive (da preparare) e chiuse negli ultimi 30 giorni. Solo il proprietario.</summary>
        [HttpGet("api/stores/{storeId:int}/reservations")]
        public async Task<IActionResult> ForStore(int storeId)
        {
            var store = await _context.Stores.AsNoTracking().FirstOrDefaultAsync(s => s.Id == storeId);
            if (store == null) return NotFound(new { message = "Negozio non trovato" });
            if (store.OwnerId != CurrentUserId()) return Forbid();
            var since = DateTime.UtcNow.AddDays(-30);
            var ids = await _context.Reservations.AsNoTracking()
                .Where(r => r.StoreId == storeId && (ReservationService.ActiveStatuses.Contains(r.Status) || r.ClosedAt >= since))
                .OrderBy(r => r.ExpiresAt).Select(r => r.Id).Take(200).ToListAsync();
            return Ok(await ToDtosAsync(ids, includeUser: true));
        }

        /// <summary>Conferma; il negozio può indicare il prezzo che chiederà in cassa (il cliente viene avvisato se cambia).</summary>
        [HttpPost("api/reservations/{id:int}/confirm")]
        [CardExchange.API.Services.Metrics.TrackFeature("store.reservation.confirm")]
        public Task<IActionResult> Confirm(int id, [FromBody(EmptyBodyBehavior = Microsoft.AspNetCore.Mvc.ModelBinding.EmptyBodyBehavior.Allow)] PriceRequest? request = null) =>
            Act(id, () => _reservations.ConfirmAsync(id, CurrentUserId(), DateTime.UtcNow, request?.PriceEur));

        /// <summary>Il negozio aggiorna il prezzo di una prenotazione attiva.</summary>
        [HttpPost("api/reservations/{id:int}/price")]
        public Task<IActionResult> SetPrice(int id, [FromBody] PriceRequest request) => Act(id, () =>
            request.PriceEur == null ? throw new ReservationException("Indica il prezzo") : _reservations.SetPriceAsync(id, CurrentUserId(), request.PriceEur.Value, DateTime.UtcNow));

        [HttpPost("api/reservations/{id:int}/pickup")]
        public Task<IActionResult> Pickup(int id, [FromBody] PickupRequest request) => Act(id, async () =>
        {
            var r = await _reservations.PickUpAsync(id, CurrentUserId(), request.Code, DateTime.UtcNow);
            this.StoreActivity()?.Record(r.StoreId, StoreActivityType.ReservationPickedUp, r.UserId, r.Id);
            return r;
        });

        /// <summary>Il negozio chiude la prenotazione senza codice: ritirata o non ritirata (anche dal popup di quelle scadute).</summary>
        [HttpPost("api/reservations/{id:int}/close")]
        [CardExchange.API.Services.Metrics.TrackFeature("store.reservation.close")]
        public Task<IActionResult> Close(int id, [FromBody] CloseRequest request) => Act(id, async () =>
        {
            var r = await _reservations.CloseByStoreAsync(id, CurrentUserId(), request.PickedUp, DateTime.UtcNow);
            if (request.PickedUp) this.StoreActivity()?.Record(r.StoreId, StoreActivityType.ReservationPickedUp, r.UserId, r.Id);
            return r;
        });

        /// <summary>
        /// Per il titolare: prenotazioni confermate con il tempo di ritiro scaduto, su cui dire se l'acquisto c'è stato.
        /// Il popup le ripropone a ogni accesso finché non si risponde.
        /// </summary>
        [HttpGet("api/reservations/store-attention")]
        public async Task<IActionResult> StoreAttention()
        {
            var me = CurrentUserId();
            var now = DateTime.UtcNow;
            var ids = await _context.Reservations.AsNoTracking()
                .Where(r => r.Store.OwnerId == me && r.Status == ReservationStatus.Confirmed && r.ExpiresAt <= now)
                .OrderBy(r => r.ExpiresAt).Select(r => r.Id).Take(20).ToListAsync();
            return Ok(await ToDtosAsync(ids, includeUser: true));
        }

        /// <summary>
        /// Carte del negozio più richieste negli ultimi 90 giorni: prenotazioni e carte aggiunte agli scambi
        /// ("Completa lo scambio"). Si contano le persone diverse; solo il titolare.
        /// </summary>
        [HttpGet("api/stores/{storeId:int}/reservations/top-cards")]
        public async Task<IActionResult> TopCards(int storeId)
        {
            var store = await _context.Stores.AsNoTracking().FirstOrDefaultAsync(s => s.Id == storeId);
            if (store == null) return NotFound(new { message = "Negozio non trovato" });
            if (store.OwnerId != CurrentUserId()) return Forbid();
            var since = DateTime.UtcNow.AddDays(-90);
            var fromReservations = await _context.Reservations.AsNoTracking().IgnoreQueryFilters()
                .Where(r => r.StoreId == storeId && r.CreatedAt >= since)
                .Select(r => new { r.Card.CardInfoId, r.UserId, Picked = r.Status == ReservationStatus.PickedUp })
                .ToListAsync();
            var fromTrades = await _context.TradeOfferStoreItems.AsNoTracking().IgnoreQueryFilters()
                .Where(i => i.StoreId == storeId && i.CreatedAt >= since)
                .Select(i => new { i.Card.CardInfoId, UserId = i.TradeOffer.SenderId, Picked = false })
                .ToListAsync();
            var top = fromReservations.Concat(fromTrades)
                .GroupBy(x => x.CardInfoId)
                .Select(g => new { CardInfoId = g.Key, People = g.Select(x => x.UserId).Distinct().Count(), Requests = g.Count(), PickedUp = g.Count(x => x.Picked) })
                .OrderByDescending(x => x.People).ThenByDescending(x => x.Requests)
                .Take(10).ToList();
            var infoIds = top.Select(t => t.CardInfoId).ToList();
            var infos = await _context.CardInfos.AsNoTracking().Where(ci => infoIds.Contains(ci.Id))
                .Select(ci => new { ci.Id, ci.Name, SetName = ci.CardSet.Name, ImageUrl = ci.ImageSmall ?? ci.ImageNormal ?? ci.ImageUrl })
                .ToDictionaryAsync(ci => ci.Id);
            return Ok(top.Where(t => infos.ContainsKey(t.CardInfoId)).Select(t => new
            {
                cardInfoId = t.CardInfoId,
                name = infos[t.CardInfoId].Name,
                setName = infos[t.CardInfoId].SetName,
                imageUrl = infos[t.CardInfoId].ImageUrl,
                people = t.People,
                requests = t.Requests,
                pickedUp = t.PickedUp
            }));
        }

        [HttpPost("api/reservations/{id:int}/cancel")]
        public Task<IActionResult> Cancel(int id) => Act(id, () => _reservations.CancelAsync(id, CurrentUserId(), DateTime.UtcNow));

        [HttpPost("api/reservations/{id:int}/no-show")]
        public Task<IActionResult> NoShow(int id) => Act(id, () => _reservations.NoShowAsync(id, CurrentUserId(), DateTime.UtcNow));

        private async Task<IActionResult> Act(int id, Func<Task<Reservation>> action)
        {
            try
            {
                var r = await action();
                return Ok(await ToDtoAsync(r.Id));
            }
            catch (ReservationException ex)
            {
                return ex.Message == "Prenotazione non trovata" ? NotFound(new { message = ex.Message }) : BadRequest(new { message = ex.Message });
            }
            catch (UnauthorizedAccessException)
            {
                return Forbid();
            }
        }

        private async Task<object> ToDtoAsync(int id) => (await ToDtosAsync(new List<int> { id }, includeUser: true)).Single();

        private async Task<List<object>> ToDtosAsync(List<int> ids, bool includeUser)
        {
            var me = CurrentUserId();
            var rows = await _context.Reservations.AsNoTracking().IgnoreQueryFilters()
                .Where(r => ids.Contains(r.Id))
                .Select(r => new
                {
                    r.Id, r.StoreId, StoreName = r.Store.Name, StoreAddress = r.Store.Address, StoreCity = r.Store.City, StoreOwnerId = r.Store.OwnerId,
                    r.CardId, CardName = r.Card.CardInfo.Name, SetName = r.Card.CardInfo.CardSet.Name,
                    ImageUrl = r.Card.CardInfo.ImageSmall ?? r.Card.CardInfo.ImageNormal ?? r.Card.CardInfo.ImageUrl,
                    Condition = r.Card.Condition, r.Card.Language, r.Card.Finish,
                    r.UserId, Username = r.User.Username,
                    r.Quantity, r.PriceEur, r.Status, r.ExpiresAt, r.PickupCode, r.CreatedAt, r.ConfirmedAt, r.ClosedAt,
                    r.OriginalPriceEur, r.PriceChangedAt, r.ReferencePriceEur,
                    FromTrade = _context.TradeOfferStoreItems.Any(i => i.ReservationId == r.Id)
                })
                .ToListAsync();
            return ids.Select(id => rows.First(x => x.Id == id)).Select(r => (object)new
            {
                r.Id, r.StoreId, r.StoreName, r.StoreAddress, r.StoreCity, r.CardId, r.CardName, r.SetName, r.ImageUrl,
                condition = r.Condition.ToString(), r.Language, finish = r.Finish.ToString(),
                r.Quantity, r.PriceEur, status = r.Status.ToString(), r.ExpiresAt, r.CreatedAt, r.ConfirmedAt, r.ClosedAt,
                // Prezzo cambiato dal negozio (con quello di partenza) o prezzo di riferimento cambiato di notte
                r.OriginalPriceEur, r.PriceChangedAt, r.ReferencePriceEur,
                // Confermata e scaduta: il negozio deve dire se l'acquisto c'è stato
                awaitingOutcome = r.Status == ReservationStatus.Confirmed && r.ExpiresAt <= DateTime.UtcNow,
                // Carta comprata per pareggiare uno scambio ("Completa lo scambio")
                fromTrade = r.FromTrade,
                // Il codice lo vede solo chi ha prenotato; il negozio lo chiede in cassa
                pickupCode = r.UserId == me ? r.PickupCode : null,
                // Il negozio vede chi ha prenotato: è l'utente ad averlo scelto prenotando
                username = includeUser && r.StoreOwnerId == me ? r.Username : null
            }).ToList();
        }

        private int CurrentUserId() =>
            int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id) ? id : 0;
    }
}
