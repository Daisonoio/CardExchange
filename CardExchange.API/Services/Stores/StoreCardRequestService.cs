using CardExchange.Core.Entities;
using CardExchange.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace CardExchange.API.Services.Stores
{
    public class StoreCardRequestException : Exception
    {
        public StoreCardRequestException(string message) : base(message) { }
    }

    /// <summary>Carta richiesta ad un negozio, aggregata: quante persone la aspettano (mostrata solo da 3 in su).</summary>
    public record StoreCardDemand(int CardInfoId, string Name, string? SetName, string? ImageUrl, int People);

    /// <summary>
    /// "Avvisami quando arriva". La persona chiede al negozio una carta (vale qualsiasi edizione: stesso nome, stesso gioco);
    /// quando il negozio la rende disponibile
    /// (carta in collezione, disponibile allo scambio, con copie non prenotate) parte una notifica e la richiesta si chiude.
    /// Il controllo gira a intervalli (<see cref="StoreBackgroundJobs"/>): vale per ogni modo di caricare le carte
    /// (aggiunta, scanner, importazione, modifica).
    /// </summary>
    public class StoreCardRequestService
    {
        /// <summary>Dopo quanto una richiesta non ancora soddisfatta scade.</summary>
        public static readonly TimeSpan Validity = TimeSpan.FromDays(120);
        /// <summary>Richieste attive per persona e negozio.</summary>
        public const int MaxActivePerStore = 30;
        /// <summary>Regola dei 3 utenti: sotto questa soglia il negozio non vede la carta.</summary>
        public const int MinPeopleShown = 3;

        private readonly ApplicationDbContext _db;
        private readonly INotificationService _notifications;
        private readonly ILogger<StoreCardRequestService> _logger;

        public StoreCardRequestService(ApplicationDbContext db, INotificationService notifications, ILogger<StoreCardRequestService> logger)
        {
            _db = db;
            _notifications = notifications;
            _logger = logger;
        }

        private static IQueryable<StoreCardRequest> Active(IQueryable<StoreCardRequest> q, DateTime nowUtc) =>
            q.Where(r => r.NotifiedAt == null && r.CancelledAt == null && r.ExpiresAt > nowUtc);

        /// <summary>Copie della carta che il titolare del negozio ha disponibili adesso.</summary>
        private IQueryable<Card> Available(int ownerId) =>
            _db.Cards.Where(c => c.UserId == ownerId && c.IsAvailableForTrade && c.Quantity - c.ReservedQuantity > 0);

        public async Task<StoreCardRequest> CreateAsync(int storeId, int userId, int cardInfoId, DateTime nowUtc)
        {
            var store = await _db.Stores.AsNoTracking().FirstOrDefaultAsync(s => s.Id == storeId && s.Status == StoreStatus.Verified)
                ?? throw new StoreCardRequestException("Negozio non trovato");
            if (store.OwnerId == userId) throw new StoreCardRequestException("Non puoi chiedere una carta al tuo negozio");
            var info = await _db.CardInfos.AsNoTracking().Where(ci => ci.Id == cardInfoId)
                .Select(ci => new { ci.Name, ci.CardSet.GameId }).FirstOrDefaultAsync()
                ?? throw new StoreCardRequestException("Carta non trovata");
            if (await Available(store.OwnerId).AnyAsync(c => c.CardInfo.Name == info.Name && c.CardInfo.CardSet.GameId == info.GameId))
                throw new StoreCardRequestException("Il negozio ha già questa carta disponibile: puoi prenotarla dalla sua scheda");

            var existing = await Active(_db.StoreCardRequests, nowUtc)
                .FirstOrDefaultAsync(r => r.StoreId == storeId && r.UserId == userId && r.CardInfo.Name == info.Name && r.CardInfo.CardSet.GameId == info.GameId);
            if (existing != null) return existing;
            if (await Active(_db.StoreCardRequests, nowUtc).CountAsync(r => r.StoreId == storeId && r.UserId == userId) >= MaxActivePerStore)
                throw new StoreCardRequestException($"Puoi avere al massimo {MaxActivePerStore} richieste attive in questo negozio");

            var request = new StoreCardRequest { StoreId = storeId, UserId = userId, CardInfoId = cardInfoId, CreatedAt = nowUtc, ExpiresAt = nowUtc + Validity };
            _db.StoreCardRequests.Add(request);
            await _db.SaveChangesAsync();

            // Quando una carta arriva a 3 persone in attesa, il negozio lo sa (una volta, senza sapere chi sono)
            var people = await Active(_db.StoreCardRequests, nowUtc)
                .Where(r => r.StoreId == storeId && r.CardInfo.Name == info.Name && r.CardInfo.CardSet.GameId == info.GameId)
                .Select(r => r.UserId).Distinct().CountAsync();
            if (people == MinPeopleShown)
                await NotifyAsync(store.OwnerId, NotificationType.StoreActivity, "Carta richiesta dai clienti",
                    $"{MinPeopleShown} persone aspettano {info.Name} da {store.Name}: le avvisiamo noi quando la rendi disponibile.", storeId, "StoreDemand");
            return request;
        }

        public async Task CancelAsync(int requestId, int userId, DateTime nowUtc)
        {
            var r = await _db.StoreCardRequests.FirstOrDefaultAsync(x => x.Id == requestId && x.UserId == userId)
                ?? throw new StoreCardRequestException("Richiesta non trovata");
            if (r.CancelledAt == null && r.NotifiedAt == null)
            {
                r.CancelledAt = nowUtc;
                await _db.SaveChangesAsync();
            }
        }

        /// <summary>Richieste attive della persona in un negozio (o in tutti, con storeId null).</summary>
        public Task<List<StoreCardRequest>> MineAsync(int userId, int? storeId, DateTime nowUtc) =>
            Active(_db.StoreCardRequests.AsNoTracking(), nowUtc)
                .Where(r => r.UserId == userId && (storeId == null || r.StoreId == storeId))
                .Include(r => r.CardInfo).ThenInclude(ci => ci.CardSet)
                .Include(r => r.Store)
                .OrderByDescending(r => r.CreatedAt).Take(100).ToListAsync();

        /// <summary>
        /// Per il titolare: carte richieste e non ancora disponibili, con il numero di persone.
        /// Solo le carte con almeno 3 persone; <paramref name="hiddenPeople"/> conta chi aspetta carte sotto soglia.
        /// </summary>
        public async Task<(List<StoreCardDemand> Cards, int TotalPeople, int HiddenCards)> DemandAsync(int storeId, DateTime nowUtc)
        {
            var rows = await Active(_db.StoreCardRequests.AsNoTracking(), nowUtc)
                .Where(r => r.StoreId == storeId)
                .Select(r => new { r.CardInfoId, r.UserId, r.CardInfo.Name, r.CardInfo.CardSet.GameId })
                .ToListAsync();
            var totalPeople = rows.Select(r => r.UserId).Distinct().Count();
            // Stessa carta in edizioni diverse: un'unica riga, con l'edizione chiesta più di recente come immagine
            var grouped = rows.GroupBy(r => (r.Name, r.GameId))
                .Select(g => new { CardInfoId = g.Last().CardInfoId, People = g.Select(x => x.UserId).Distinct().Count() })
                .ToList();
            var shown = grouped.Where(g => g.People >= MinPeopleShown).OrderByDescending(g => g.People).Take(50).ToList();
            var ids = shown.Select(g => g.CardInfoId).ToList();
            var infos = await _db.CardInfos.AsNoTracking().Where(ci => ids.Contains(ci.Id))
                .Select(ci => new { ci.Id, ci.Name, SetName = ci.CardSet.Name, Image = ci.ImageSmall ?? ci.PokemonImageSmall ?? ci.YuGiOhImageSmall ?? ci.OnePieceImageSmall ?? ci.ImageUrl })
                .ToDictionaryAsync(ci => ci.Id);
            var cards = shown.Where(g => infos.ContainsKey(g.CardInfoId))
                .Select(g => new StoreCardDemand(g.CardInfoId, infos[g.CardInfoId].Name, infos[g.CardInfoId].SetName, infos[g.CardInfoId].Image, g.People))
                .ToList();
            // Sotto i 3 utenti il totale delle persone si mostra solo se a sua volta è almeno 3
            return (cards, totalPeople >= MinPeopleShown ? totalPeople : 0, grouped.Count - shown.Count);
        }

        /// <summary>
        /// Richieste soddisfatte: il negozio ha ora la carta disponibile. Notifica a ognuna (una volta) e chiude la richiesta.
        /// Chiude anche quelle scadute. Restituisce quante notifiche sono partite.
        /// </summary>
        public async Task<int> SweepAsync(DateTime nowUtc, CancellationToken ct = default)
        {
            var matches = await Active(_db.StoreCardRequests, nowUtc)
                .Where(r => r.Store.Status == StoreStatus.Verified
                    && _db.Cards.Any(c => c.UserId == r.Store.OwnerId && c.IsAvailableForTrade && c.Quantity - c.ReservedQuantity > 0
                        && c.CardInfo.Name == r.CardInfo.Name && c.CardInfo.CardSet.GameId == r.CardInfo.CardSet.GameId))
                .Include(r => r.Store).Include(r => r.CardInfo)
                .OrderBy(r => r.Id).Take(500)
                .ToListAsync(ct);
            foreach (var r in matches) r.NotifiedAt = nowUtc;
            if (matches.Count > 0) await _db.SaveChangesAsync(ct);
            foreach (var r in matches)
                await NotifyAsync(r.UserId, NotificationType.CardArrived, "La carta che aspettavi è arrivata",
                    $"{r.Store.Name} ha ora disponibile {r.CardInfo.Name}: puoi prenotarla dalla scheda del negozio.", r.StoreId, "Store");
            return matches.Count;
        }

        private async Task NotifyAsync(int userId, NotificationType type, string title, string body, int refId, string refType)
        {
            try
            {
                await _notifications.SendAsync(userId, type, title, body, refId, refType);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Notifica \"Avvisami quando arriva\" non inviata a {UserId}", userId);
            }
        }
    }
}
