using System.Security.Cryptography;
using CardExchange.Core.Entities;
using CardExchange.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace CardExchange.API.Services.Stores
{
    public class TraderOfferException : Exception
    {
        public TraderOfferException(string message) : base(message) { }
    }

    /// <summary>
    /// "Offerta per chi scambia da te": il negozio indica un'offerta (es. "-10% sulle buste"); chi ha un incontro
    /// confermato in quel negozio vede l'offerta con un codice personale, e il negozio lo riscatta in cassa
    /// solo quando vende. Nessun pagamento passa dall'app: l'importo serve solo alle statistiche del negozio.
    /// </summary>
    public class TraderOfferService
    {
        public const int MaxTextLength = 120;
        /// <summary>Il codice vale fino a 3 giorni dopo l'incontro.</summary>
        public static readonly TimeSpan ValidAfterMeetup = TimeSpan.FromDays(3);
        private const string CodeAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

        private readonly ApplicationDbContext _db;

        public TraderOfferService(ApplicationDbContext db) => _db = db;

        public record OfferView(int StoreId, string StoreName, string Text, string Code, DateTime ExpiresAt, bool Redeemed);

        public async Task<Store> SetAsync(int storeId, int ownerId, string? text, bool active)
        {
            var store = await _db.Stores.FirstOrDefaultAsync(s => s.Id == storeId) ?? throw new TraderOfferException("Negozio non trovato");
            if (store.OwnerId != ownerId) throw new UnauthorizedAccessException();
            text = text?.Trim();
            if (active && string.IsNullOrEmpty(text)) throw new TraderOfferException("Scrivi l'offerta, ad esempio \"-10% sulle buste\"");
            if (text?.Length > MaxTextLength) throw new TraderOfferException($"L'offerta può avere al massimo {MaxTextLength} caratteri");
            store.TraderOffer = string.IsNullOrEmpty(text) ? null : text;
            store.TraderOfferActive = active && store.TraderOffer != null;
            await _db.SaveChangesAsync();
            return store;
        }

        /// <summary>
        /// Offerta e codice personale per un partecipante di un incontro confermato in un negozio con l'offerta attiva.
        /// Il codice nasce alla prima richiesta e resta lo stesso. Null se non c'è nulla da mostrare.
        /// </summary>
        public async Task<OfferView?> ForMeetupAsync(int meetupId, int userId, DateTime nowUtc)
        {
            var meetup = await _db.TradeMeetups.Include(m => m.TradeOffer).Include(m => m.Store)
                .FirstOrDefaultAsync(m => m.Id == meetupId);
            if (meetup?.Store == null) return null;
            if (meetup.TradeOffer.SenderId != userId && meetup.TradeOffer.ReceiverId != userId) return null;

            var existing = await _db.TraderOfferCodes.FirstOrDefaultAsync(c => c.TradeMeetupId == meetupId && c.UserId == userId);
            if (existing != null)
                return new OfferView(meetup.Store.Id, meetup.Store.Name, existing.OfferText, existing.Code, existing.ExpiresAt, existing.RedeemedAt != null);

            var store = meetup.Store;
            if (meetup.Status != MeetupStatus.Accepted || !store.TraderOfferActive || string.IsNullOrEmpty(store.TraderOffer)) return null;
            var expires = meetup.ScheduledAt + ValidAfterMeetup;
            if (expires <= nowUtc) return null;

            var code = new TraderOfferCode
            {
                StoreId = store.Id, UserId = userId, TradeMeetupId = meetupId, OfferText = store.TraderOffer,
                Code = await UniqueCodeAsync(store.Id), ExpiresAt = expires
            };
            _db.TraderOfferCodes.Add(code);
            await _db.SaveChangesAsync();
            return new OfferView(store.Id, store.Name, code.OfferText, code.Code, code.ExpiresAt, false);
        }

        /// <summary>Il negozio riscatta il codice in cassa (una volta sola), indicando se vuole quanto ha speso il cliente.</summary>
        public async Task<TraderOfferCode> RedeemAsync(int storeId, int ownerId, string code, decimal? amountEur, DateTime nowUtc)
        {
            var store = await _db.Stores.AsNoTracking().FirstOrDefaultAsync(s => s.Id == storeId) ?? throw new TraderOfferException("Negozio non trovato");
            if (store.OwnerId != ownerId) throw new UnauthorizedAccessException();
            if (amountEur is < 0 or > 100_000) throw new TraderOfferException("Importo non valido");
            var normalized = (code ?? string.Empty).Trim().ToUpperInvariant();
            var row = await _db.TraderOfferCodes.FirstOrDefaultAsync(c => c.StoreId == storeId && c.Code == normalized)
                      ?? throw new TraderOfferException("Codice non trovato");
            if (row.RedeemedAt != null) throw new TraderOfferException("Codice già usato");
            if (row.ExpiresAt <= nowUtc) throw new TraderOfferException("Codice scaduto");
            row.RedeemedAt = nowUtc;
            row.AmountEur = amountEur.HasValue ? Math.Round(amountEur.Value, 2) : null;
            await _db.SaveChangesAsync();
            return row;
        }

        private async Task<string> UniqueCodeAsync(int storeId)
        {
            for (var i = 0; i < 10; i++)
            {
                var code = new string(Enumerable.Range(0, 6).Select(_ => CodeAlphabet[RandomNumberGenerator.GetInt32(CodeAlphabet.Length)]).ToArray());
                if (!await _db.TraderOfferCodes.AnyAsync(c => c.StoreId == storeId && c.Code == code)) return code;
            }
            throw new TraderOfferException("Riprova tra poco");
        }
    }
}
