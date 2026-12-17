using System.Security.Claims;
using CardExchange.API.Services;
using CardExchange.Core.Entities;
using CardExchange.Core.Rules;
using CardExchange.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CardExchange.API.Controllers
{
    /// <summary>
    /// Home del collezionista: "Primi passi" (posizione, wishlist, carte da scambiare, negozio di casa, primo scambio, notifiche)
    /// e un consiglio del momento calcolato sui suoi dati (carte della wishlist vicine, carte tutte su "Tengo", negozio di casa,
    /// eventi e tavoli del negozio di casa). Sono consigli d'uso, non promozioni: valgono uguali per tutti, minorenni compresi.
    /// </summary>
    [ApiController]
    [Authorize]
    public class GettingStartedController : ControllerBase
    {
        public record Tip(string Key, string Title, string Body, string Path, int Priority);

        private readonly ApplicationDbContext _context;

        public GettingStartedController(ApplicationDbContext context) => _context = context;

        [HttpGet("api/me/getting-started")]
        public async Task<IActionResult> Get([FromServices] NearbyWishlistMatches nearby)
        {
            var me = int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id) ? id : 0;
            var user = await _context.Users.AsNoTracking().Include(u => u.Location).FirstOrDefaultAsync(u => u.Id == me);
            if (user == null) return NotFound();
            var now = DateTime.UtcNow;

            var hasLocation = user.Location?.Latitude != null && user.Location.Longitude != null;
            var wishlist = await _context.WishlistItems.CountAsync(w => w.UserId == me);
            var cards = await _context.Cards.CountAsync(c => c.UserId == me);
            var tradeable = await _context.Cards.CountAsync(c => c.UserId == me && c.IsAvailableForTrade);
            var trades = await _context.TradeOffers.CountAsync(t => t.SenderId == me || t.ReceiverId == me);
            var push = await _context.PushSubscriptions.AnyAsync(p => p.UserId == me);

            var steps = new
            {
                location = hasLocation,
                wishlist,
                tradeable,
                homeStore = user.HomeStoreId != null,
                firstTrade = trades > 0,
                notifications = push
            };

            var tips = new List<Tip>();
            if (hasLocation)
            {
                var lat = (double)user.Location!.Latitude!.Value;
                var lon = (double)user.Location.Longitude!.Value;
                var radius = Math.Min(Math.Max(user.Location.MaxDistanceKm, 1), ProfileCatalog.RadiusKm);

                // Carte della wishlist vicine, ma nessuno scambio proposto nell'ultimo mese
                if (wishlist > 0 && !await _context.TradeOffers.AnyAsync(t => t.SenderId == me && t.CreatedAt >= now.AddDays(-30)))
                {
                    var matches = await nearby.FindAsync(me, lat, lon, radius, null, 50);
                    if (matches.Count > 0)
                        tips.Add(new Tip("wishlistNearby",
                            matches.Count == 1 ? "Una carta che cerchi è vicino a te" : $"{matches.Count} carte che cerchi sono vicino a te",
                            "Apri il Match: vedi chi le ha e cosa cerca tra le tue carte, poi proponi uno scambio da fare in negozio.",
                            "/matchmaking", 10));
                }

                // Nessun negozio di casa ma un negozio verificato in zona
                if (user.HomeStoreId == null)
                {
                    var stores = await _context.Stores.AsNoTracking().Where(s => s.Status == StoreStatus.Verified)
                        .Select(s => new { s.Latitude, s.Longitude }).ToListAsync();
                    var near = stores.Count(s => Geo.DistanceKm(lat, lon, (double)s.Latitude, (double)s.Longitude) <= radius);
                    if (near > 0)
                        tips.Add(new Tip("homeStore", "Scegli il tuo negozio di casa",
                            near == 1 ? "C'è un negozio in zona: sceglilo e ti proporremo lì gli scambi, in un posto sicuro."
                                      : $"Ci sono {near} negozi in zona: scegline uno e ti proporremo lì gli scambi, in un posto sicuro.",
                            "/local", 7));
                }
            }

            // Tante carte, nessuna disponibile allo scambio: gli altri non le vedono
            if (cards >= 5 && tradeable == 0)
                tips.Add(new Tip("keepCards", $"Hai {cards} carte, tutte su \"Tengo\"",
                    "Segna come disponibili quelle che scambieresti: così chi le cerca vicino a te le trova e ti propone uno scambio.",
                    "/collection", 8));

            // Negozio di casa: eventi in programma e tavoli da gioco
            if (user.HomeStoreId is int homeId)
            {
                var store = await _context.Stores.AsNoTracking().FirstOrDefaultAsync(s => s.Id == homeId && s.Status == StoreStatus.Verified);
                if (store != null)
                {
                    var events = await _context.Events.CountAsync(e => e.StoreId == homeId && e.StartDate > now && e.StartDate < now.AddDays(14)
                        && e.Status == EventStatus.Published);
                    if (events > 0)
                        tips.Add(new Tip("homeEvents", events == 1 ? $"{store.Name} ha un evento in programma" : $"{store.Name} ha {events} eventi in programma",
                            "Tornei e serate nelle prossime due settimane: iscriviti dalla scheda del negozio.", $"/stores/{homeId}", 5));
                    if (await _context.PlayTables.AnyAsync(t => t.StoreId == homeId && t.IsActive)
                        && !await _context.TableBookings.AnyAsync(b => b.HostId == me || b.Seats.Any(s => s.UserId == me)))
                        tips.Add(new Tip("homeTables", $"Da {store.Name} si possono prenotare i tavoli",
                            "Prenota un tavolo per giocare o unisciti a una partita dove c'è posto.", $"/stores/{homeId}/tables", 4));
                }
            }

            return Ok(new { steps, tips = tips.OrderByDescending(t => t.Priority).Take(3).Select(t => new { t.Key, t.Title, t.Body, t.Path }) });
        }
    }
}
