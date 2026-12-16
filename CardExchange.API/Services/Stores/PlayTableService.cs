using CardExchange.API.Hubs;
using CardExchange.API.Services.Entitlements;
using CardExchange.API.Services.Moderation;
using CardExchange.Core.Entities;
using CardExchange.Core.Rules;
using CardExchange.Infrastructure.Data;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace CardExchange.API.Services.Stores
{
    public class PlayTableException : Exception
    {
        public PlayTableException(string message) : base(message) { }
    }

    public record TableInput(int? Id, string? Name, int Seats);
    public record BookingInput(int TableId, DateOnly Date, TimeOnly Start, int DurationMinutes, int? GameId, string? Format, int PartySize, bool OpenToOthers);

    public record TableSeatView(int Id, string Username, string Status, DateTime RequestedAt, DateTime? AutoAcceptAt, bool AutoAccepted);
    public record TableBookingView(
        int Id, int TableId, DateTime StartsAt, DateTime EndsAt, string? Format, int? GameId, string? GameName,
        int PartySize, int Taken, int FreeSeats, bool OpenToOthers, string Status,
        bool IsHost, string? HostUsername, string? MySeatStatus, int? MySeatId, DateTime? MyAutoAcceptAt,
        IReadOnlyList<TableSeatView>? Seats);
    public record PlayTableView(int Id, string Name, int Seats, IReadOnlyList<TableBookingView> Bookings);
    public record TablesDayView(int StoreId, string StoreName, bool IsOwner, bool CanBook, DateOnly Date, IReadOnlyList<PlayTableView> Tables);
    public record MyTableBookingView(int StoreId, string StoreName, int TableId, string TableName, TableBookingView Booking);

    /// <summary>
    /// Tavoli da gioco dei negozi. Il negozio indica tavoli e posti; i collezionisti prenotano una fascia oraria o chiedono
    /// di unirsi ai posti liberi di un tavolo già prenotato. Chi ha prenotato accetta o rifiuta; senza risposta la richiesta è
    /// accettata dopo un'ora (o all'inizio della partita). Con minorenni o età non indicata: solo tra le 9 e le 20.
    /// Ogni modifica avvisa in tempo reale chi sta guardando i tavoli del negozio (gruppo SignalR "store_tables_{id}").
    /// </summary>
    public class PlayTableService
    {
        private readonly ApplicationDbContext _db;
        private readonly IEntitlementService _entitlements;
        private readonly IUserBlockService _blocks;
        private readonly INotificationService _notifications;
        private readonly IHubContext<NotificationHub>? _hub;
        private readonly ILogger<PlayTableService> _logger;

        public PlayTableService(ApplicationDbContext db, IEntitlementService entitlements, IUserBlockService blocks,
            INotificationService notifications, ILogger<PlayTableService> logger, IHubContext<NotificationHub>? hub = null)
        {
            _db = db;
            _entitlements = entitlements;
            _blocks = blocks;
            _notifications = notifications;
            _logger = logger;
            _hub = hub;
        }

        public static string GroupName(int storeId) => $"store_tables_{storeId}";

        private static readonly TableSeatStatus[] SeatStatusesHeld = { TableSeatStatus.Pending, TableSeatStatus.Accepted };

        // ------------------------------------------------------------------ Tavoli del negozio

        /// <summary>Il negozio gestisce i tavoli se è verificato e il titolare ha le prenotazioni tra le sue funzioni.</summary>
        public async Task<bool> StoreOffersTablesAsync(Store store) =>
            store.Status == StoreStatus.Verified && await _entitlements.HasAsync(store.OwnerId, Capability.Reservations);

        private async Task<Store> OwnedStoreAsync(int storeId, int ownerId)
        {
            var store = await _db.Stores.FirstOrDefaultAsync(s => s.Id == storeId) ?? throw new PlayTableException("Negozio non trovato");
            if (store.OwnerId != ownerId) throw new PlayTableException("Solo il titolare può gestire i tavoli");
            if (!await StoreOffersTablesAsync(store)) throw new PlayTableException("I tavoli da gioco non sono disponibili per questo negozio");
            return store;
        }

        public Task<List<PlayTable>> TablesAsync(int storeId) =>
            _db.PlayTables.AsNoTracking().Where(t => t.StoreId == storeId && t.IsActive)
                .OrderBy(t => t.SortOrder).ThenBy(t => t.Id).ToListAsync();

        /// <summary>
        /// Salva l'elenco dei tavoli: quelli con Id si aggiornano, quelli senza si aggiungono, quelli mancanti si tolgono.
        /// Un tavolo con prenotazioni future non si toglie e non scende sotto i posti già occupati.
        /// </summary>
        public async Task<List<PlayTable>> SaveTablesAsync(int storeId, int ownerId, IReadOnlyList<TableInput> input, DateTime nowUtc)
        {
            await OwnedStoreAsync(storeId, ownerId);
            if (input.Count > TableBookingRules.MaxTables) throw new PlayTableException($"Al massimo {TableBookingRules.MaxTables} tavoli");
            foreach (var t in input)
                if (t.Seats < TableBookingRules.MinSeats || t.Seats > TableBookingRules.MaxSeats)
                    throw new PlayTableException($"Ogni tavolo può avere da {TableBookingRules.MinSeats} a {TableBookingRules.MaxSeats} posti");

            var existing = await _db.PlayTables.Where(t => t.StoreId == storeId && t.IsActive).ToListAsync();
            var future = await _db.TableBookings.Where(b => b.StoreId == storeId && b.Status == TableBookingStatus.Active && b.EndsAt > nowUtc)
                .Select(b => new { b.TableId, b.PartySize, Held = b.Seats.Count(s => SeatStatusesHeld.Contains(s.Status)) })
                .ToListAsync();

            var keep = input.Where(t => t.Id != null).Select(t => t.Id!.Value).ToHashSet();
            foreach (var t in existing.Where(t => !keep.Contains(t.Id)))
            {
                if (future.Any(f => f.TableId == t.Id))
                    throw new PlayTableException($"{t.Name} ha prenotazioni in programma: annullale prima di toglierlo");
                t.IsActive = false;
            }
            var order = 0;
            foreach (var t in input)
            {
                order++;
                var name = string.IsNullOrWhiteSpace(t.Name) ? $"Tavolo {order}" : t.Name.Trim();
                if (name.Length > 40) name = name[..40];
                if (t.Id is { } id)
                {
                    var table = existing.FirstOrDefault(x => x.Id == id) ?? throw new PlayTableException("Tavolo non trovato");
                    var maxTaken = future.Where(f => f.TableId == id).Select(f => f.PartySize + f.Held).DefaultIfEmpty(0).Max();
                    if (t.Seats < maxTaken)
                        throw new PlayTableException($"{table.Name} ha già {maxTaken} posti prenotati: non può averne meno");
                    table.Name = name; table.Seats = t.Seats; table.SortOrder = order; table.UpdatedAt = nowUtc;
                }
                else
                {
                    _db.PlayTables.Add(new PlayTable { StoreId = storeId, Name = name, Seats = t.Seats, SortOrder = order, CreatedAt = nowUtc });
                }
            }
            await _db.SaveChangesAsync();
            await BroadcastAsync(storeId);
            return await TablesAsync(storeId);
        }

        // ------------------------------------------------------------------ Vista del giorno

        private static (DateTime From, DateTime To) DayRange(DateOnly date)
        {
            var start = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
            return (TimeZoneInfo.ConvertTimeToUtc(start, TimeZones.Italy), TimeZoneInfo.ConvertTimeToUtc(start.AddDays(1), TimeZones.Italy));
        }

        public async Task<TablesDayView> DayAsync(int storeId, DateOnly date, int viewerId, DateTime nowUtc)
        {
            var store = await _db.Stores.AsNoTracking().FirstOrDefaultAsync(s => s.Id == storeId && s.Status == StoreStatus.Verified)
                ?? throw new PlayTableException("Negozio non trovato");
            var offers = await StoreOffersTablesAsync(store);
            var isOwner = store.OwnerId == viewerId;
            var tables = offers ? await TablesAsync(storeId) : new List<PlayTable>();
            var (from, to) = DayRange(date);
            var bookings = await _db.TableBookings.AsNoTracking()
                .Where(b => b.StoreId == storeId && b.Status == TableBookingStatus.Active && b.StartsAt < to && b.EndsAt > from)
                .Include(b => b.Host).Include(b => b.Game).Include(b => b.Seats).ThenInclude(s => s.User)
                .OrderBy(b => b.StartsAt).ToListAsync();
            var views = tables.Select(t => new PlayTableView(t.Id, t.Name, t.Seats,
                bookings.Where(b => b.TableId == t.Id).Select(b => View(b, t.Seats, viewerId, isOwner, nowUtc)).ToList())).ToList();
            return new TablesDayView(storeId, store.Name, isOwner, offers && !isOwner, date, views);
        }

        private static TableBookingView View(TableBooking b, int tableSeats, int viewerId, bool viewerIsOwner, DateTime nowUtc)
        {
            var seats = b.Seats.Select(s => new
            {
                Seat = s,
                Status = TableBookingRules.EffectiveStatus(s.Status, s.CreatedAt, b.StartsAt, nowUtc)
            }).ToList();
            var held = seats.Count(s => TableBookingRules.HoldsSeat(s.Status));
            var isHost = b.HostId == viewerId;
            var mine = seats.Where(s => s.Seat.UserId == viewerId).OrderByDescending(s => s.Seat.CreatedAt).FirstOrDefault();
            // Stato della propria richiesta: in attesa, accettata o rifiutata (chi ha lasciato il tavolo torna a poter chiedere)
            TableSeatStatus? myStatus = mine != null && (TableBookingRules.HoldsSeat(mine.Status) || mine.Status == TableSeatStatus.Rejected) ? mine.Status : null;
            var amAccepted = myStatus == TableSeatStatus.Accepted;
            // Chi è al tavolo lo vedono solo chi ha prenotato e il negozio; chi si è unito vede chi ha prenotato
            IReadOnlyList<TableSeatView>? seatViews = isHost || viewerIsOwner
                ? seats.Where(s => s.Status != TableSeatStatus.Left).Select(s => new TableSeatView(s.Seat.Id, s.Seat.User.Username, s.Status.ToString(), s.Seat.CreatedAt,
                    s.Status == TableSeatStatus.Pending ? TableBookingRules.AutoAcceptAt(s.Seat.CreatedAt, b.StartsAt) : null,
                    s.Seat.AutoAccepted || (s.Seat.Status == TableSeatStatus.Pending && s.Status == TableSeatStatus.Accepted))).ToList()
                : null;
            return new TableBookingView(b.Id, b.TableId, b.StartsAt, b.EndsAt, b.Format, b.GameId, b.Game?.Name,
                b.PartySize, b.PartySize + held, TableBookingRules.FreeSeats(tableSeats, b.PartySize, held), b.OpenToOthers, b.Status.ToString(),
                isHost, isHost || viewerIsOwner || amAccepted ? b.Host.Username : null,
                myStatus?.ToString(), mine != null && myStatus != null ? mine.Seat.Id : null,
                myStatus == TableSeatStatus.Pending ? TableBookingRules.AutoAcceptAt(mine!.Seat.CreatedAt, b.StartsAt) : null,
                seatViews);
        }

        /// <summary>Prenotazioni in programma della persona: organizzate o a cui partecipa.</summary>
        public async Task<List<MyTableBookingView>> MineAsync(int userId, DateTime nowUtc)
        {
            var bookings = await _db.TableBookings.AsNoTracking()
                .Where(b => b.Status == TableBookingStatus.Active && b.EndsAt > nowUtc
                    && (b.HostId == userId || b.Seats.Any(s => s.UserId == userId && SeatStatusesHeld.Contains(s.Status))))
                .Include(b => b.Store).Include(b => b.Table).Include(b => b.Host).Include(b => b.Game).Include(b => b.Seats).ThenInclude(s => s.User)
                .OrderBy(b => b.StartsAt).Take(50).ToListAsync();
            return bookings.Select(b => new MyTableBookingView(b.StoreId, b.Store.Name, b.TableId, b.Table.Name,
                View(b, b.Table.Seats, userId, b.Store.OwnerId == userId, nowUtc))).ToList();
        }

        // ------------------------------------------------------------------ Prenotare

        private static bool IsMinorOrUnknown(User u, DateTime nowUtc) =>
            ChatSafetyRules.IsMinorOrUnknown(u.BirthDate, DateOnly.FromDateTime(nowUtc));

        private static bool InMinorHours(DateTime start, DateTime end) =>
            TableBookingRules.WithinMinorHours(start, end, TimeZones.Italy, ChatSafety.MeetupFromHour, ChatSafety.MeetupToHour);

        /// <summary>Altre prenotazioni della persona (organizzate o con un posto) nella stessa fascia oraria.</summary>
        private Task<bool> BusyAsync(int userId, DateTime start, DateTime end, int? exceptBookingId = null) =>
            _db.TableBookings.AnyAsync(b => b.Id != exceptBookingId && b.Status == TableBookingStatus.Active && b.StartsAt < end && start < b.EndsAt
                && (b.HostId == userId || b.Seats.Any(s => s.UserId == userId && SeatStatusesHeld.Contains(s.Status))));

        public async Task<TableBooking> CreateBookingAsync(int storeId, int hostId, BookingInput input, DateTime nowUtc)
        {
            var store = await _db.Stores.AsNoTracking().FirstOrDefaultAsync(s => s.Id == storeId) ?? throw new PlayTableException("Negozio non trovato");
            if (!await StoreOffersTablesAsync(store)) throw new PlayTableException("I tavoli di questo negozio non sono prenotabili");
            if (store.OwnerId == hostId) throw new PlayTableException("Il titolare non prenota i tavoli del proprio negozio");
            var table = await _db.PlayTables.AsNoTracking().FirstOrDefaultAsync(t => t.Id == input.TableId && t.StoreId == storeId && t.IsActive)
                ?? throw new PlayTableException("Tavolo non trovato");
            var host = await _db.Users.AsNoTracking().FirstAsync(u => u.Id == hostId);

            var localStart = input.Date.ToDateTime(input.Start, DateTimeKind.Unspecified);
            var start = TimeZoneInfo.ConvertTimeToUtc(localStart, TimeZones.Italy);
            var end = start.AddMinutes(input.DurationMinutes);
            var timeError = TableBookingRules.ValidateTimes(start, end, nowUtc);
            if (timeError != null) throw new PlayTableException(timeError);
            if (input.PartySize < 1 || input.PartySize > table.Seats)
                throw new PlayTableException($"{table.Name} ha {table.Seats} posti: indica da 1 a {table.Seats} persone");
            var format = TableBookingRules.CleanFormat(input.Format, out var formatError);
            if (formatError != null) throw new PlayTableException(formatError);
            if (input.GameId is { } gid && !await _db.Games.AnyAsync(g => g.Id == gid)) throw new PlayTableException("Gioco non trovato");
            if (IsMinorOrUnknown(host, nowUtc) && !InMinorHours(start, end))
                throw new PlayTableException($"Puoi prenotare un tavolo tra le {ChatSafety.MeetupFromHour}:00 e le {ChatSafety.MeetupToHour}:00.");

            if (await _db.TableBookings.CountAsync(b => b.HostId == hostId && b.Status == TableBookingStatus.Active && b.EndsAt > nowUtc) >= TableBookingRules.MaxActiveBookingsPerHost)
                throw new PlayTableException($"Puoi avere al massimo {TableBookingRules.MaxActiveBookingsPerHost} tavoli prenotati in programma");
            if (await _db.TableBookings.AnyAsync(b => b.TableId == table.Id && b.Status == TableBookingStatus.Active && b.StartsAt < end && start < b.EndsAt))
                throw new PlayTableException($"{table.Name} è già prenotato in quella fascia oraria");
            if (await BusyAsync(hostId, start, end))
                throw new PlayTableException("Hai già un tavolo in quella fascia oraria");

            var booking = new TableBooking
            {
                StoreId = storeId, TableId = table.Id, HostId = hostId, StartsAt = start, EndsAt = end,
                GameId = input.GameId, Format = format, PartySize = input.PartySize, OpenToOthers = input.OpenToOthers, CreatedAt = nowUtc
            };
            _db.TableBookings.Add(booking);
            await _db.SaveChangesAsync();
            await NotifyAsync(store.OwnerId, "Tavolo prenotato",
                $"{table.Name} prenotato per {TimeZones.FormatWhen(start, null)} ({input.PartySize} persone).", storeId, "StoreTables");
            await BroadcastAsync(storeId);
            return booking;
        }

        private async Task<TableBooking> BookingAsync(int bookingId) =>
            await _db.TableBookings.Include(b => b.Store).Include(b => b.Table).Include(b => b.Host).Include(b => b.Seats).ThenInclude(s => s.User)
                .FirstOrDefaultAsync(b => b.Id == bookingId) ?? throw new PlayTableException("Prenotazione non trovata");

        public async Task<TableBookingSeat> JoinAsync(int bookingId, int userId, DateTime nowUtc)
        {
            var b = await BookingAsync(bookingId);
            if (b.Status != TableBookingStatus.Active || b.EndsAt <= nowUtc) throw new PlayTableException("Questo tavolo non è più disponibile");
            if (b.HostId == userId) throw new PlayTableException("Questo tavolo l'hai prenotato tu");
            if (b.Store.OwnerId == userId) throw new PlayTableException("Il titolare non si unisce ai tavoli del proprio negozio");
            if (!b.OpenToOthers) throw new PlayTableException("Chi ha prenotato questo tavolo non accetta altri giocatori");
            if (b.Seats.Any(s => s.UserId == userId && TableBookingRules.HoldsSeat(s.Status))) throw new PlayTableException("Hai già chiesto di unirti a questo tavolo");
            if (b.Seats.Any(s => s.UserId == userId && s.Status == TableSeatStatus.Rejected))
                throw new PlayTableException("Non puoi unirti a questo tavolo");

            var held = b.Seats.Count(s => TableBookingRules.HoldsSeat(s.Status));
            if (TableBookingRules.FreeSeats(b.Table.Seats, b.PartySize, held) <= 0) throw new PlayTableException("Il tavolo è al completo");

            var joiner = await _db.Users.AsNoTracking().FirstAsync(u => u.Id == userId);
            var others = new List<int> { b.HostId };
            others.AddRange(b.Seats.Where(s => TableBookingRules.HoldsSeat(s.Status)).Select(s => s.UserId));
            var blocked = await _blocks.GetBlockedUserIdsAsync(userId);
            // Motivo generico: non si dice chi ha bloccato chi
            if (others.Any(blocked.Contains)) throw new PlayTableException("Non puoi unirti a questo tavolo");
            if (IsMinorOrUnknown(joiner, nowUtc) && !InMinorHours(b.StartsAt, b.EndsAt))
                throw new PlayTableException($"Puoi unirti solo a tavoli tra le {ChatSafety.MeetupFromHour}:00 e le {ChatSafety.MeetupToHour}:00.");
            if (await BusyAsync(userId, b.StartsAt, b.EndsAt, b.Id)) throw new PlayTableException("Hai già un tavolo in quella fascia oraria");

            var seat = new TableBookingSeat { BookingId = b.Id, UserId = userId, Status = TableSeatStatus.Pending, CreatedAt = nowUtc };
            _db.TableBookingSeats.Add(seat);
            await _db.SaveChangesAsync();
            var autoAt = TableBookingRules.AutoAcceptAt(nowUtc, b.StartsAt);
            await NotifyAsync(b.HostId, "Qualcuno vuole unirsi al tuo tavolo",
                $"@{joiner.Username} chiede di unirsi a {b.Table.Name} da {b.Store.Name} ({TimeZones.FormatWhen(b.StartsAt, null)}). Se non rispondi, viene accettato alle {TimeZones.FormatTime(autoAt, null)}.",
                b.StoreId, "StoreTables");
            await BroadcastAsync(b.StoreId);
            return seat;
        }

        /// <summary>Chi ha prenotato accetta o rifiuta una richiesta ancora in attesa.</summary>
        public async Task DecideAsync(int seatId, int hostId, bool accept, DateTime nowUtc)
        {
            var seat = await _db.TableBookingSeats.Include(s => s.User).Include(s => s.Booking).ThenInclude(b => b.Table)
                .Include(s => s.Booking).ThenInclude(b => b.Store)
                .FirstOrDefaultAsync(s => s.Id == seatId) ?? throw new PlayTableException("Richiesta non trovata");
            var b = seat.Booking;
            if (b.HostId != hostId) throw new PlayTableException("Solo chi ha prenotato il tavolo può rispondere");
            if (b.Status != TableBookingStatus.Active) throw new PlayTableException("La prenotazione è stata annullata");
            var effective = TableBookingRules.EffectiveStatus(seat.Status, seat.CreatedAt, b.StartsAt, nowUtc);
            if (seat.Status != TableSeatStatus.Pending) throw new PlayTableException("Hai già risposto a questa richiesta");
            if (effective != TableSeatStatus.Pending) throw new PlayTableException("La richiesta è già stata accettata in automatico");

            seat.Status = accept ? TableSeatStatus.Accepted : TableSeatStatus.Rejected;
            seat.DecidedAt = nowUtc;
            await _db.SaveChangesAsync();
            await NotifyAsync(seat.UserId, accept ? "Sei al tavolo" : "Richiesta non accettata",
                accept
                    ? $"La tua richiesta per {b.Table.Name} da {b.Store.Name} ({TimeZones.FormatWhen(b.StartsAt, null)}) è stata accettata."
                    : $"La tua richiesta per {b.Table.Name} da {b.Store.Name} ({TimeZones.FormatWhen(b.StartsAt, null)}) non è stata accettata.",
                b.StoreId, "StoreTables");
            await BroadcastAsync(b.StoreId);
        }

        /// <summary>La persona lascia il tavolo (o ritira la richiesta).</summary>
        public async Task LeaveAsync(int bookingId, int userId, DateTime nowUtc)
        {
            var b = await BookingAsync(bookingId);
            var seat = b.Seats.Where(s => s.UserId == userId && TableBookingRules.HoldsSeat(s.Status)).OrderByDescending(s => s.CreatedAt).FirstOrDefault()
                ?? throw new PlayTableException("Non sei a questo tavolo");
            seat.Status = TableSeatStatus.Left;
            seat.DecidedAt = nowUtc;
            await _db.SaveChangesAsync();
            if (b.Status == TableBookingStatus.Active && b.EndsAt > nowUtc)
                await NotifyAsync(b.HostId, "Un posto si è liberato",
                    $"@{seat.User.Username} ha lasciato {b.Table.Name} ({TimeZones.FormatWhen(b.StartsAt, null)}).", b.StoreId, "StoreTables");
            await BroadcastAsync(b.StoreId);
        }

        /// <summary>Annullamento da chi ha prenotato o dal negozio: avvisa tutti quelli che avevano un posto.</summary>
        public async Task CancelBookingAsync(int bookingId, int userId, DateTime nowUtc)
        {
            var b = await BookingAsync(bookingId);
            var byStore = b.Store.OwnerId == userId;
            if (b.HostId != userId && !byStore) throw new PlayTableException("Non puoi annullare questa prenotazione");
            if (b.Status != TableBookingStatus.Active) return;
            b.Status = byStore && b.HostId != userId ? TableBookingStatus.CancelledByStore : TableBookingStatus.Cancelled;
            b.CancelledAt = nowUtc;
            await _db.SaveChangesAsync();

            var when = TimeZones.FormatWhen(b.StartsAt, null);
            var people = b.Seats.Where(s => TableBookingRules.HoldsSeat(TableBookingRules.EffectiveStatus(s.Status, s.CreatedAt, b.StartsAt, nowUtc)))
                .Select(s => s.UserId).ToList();
            if (b.Status == TableBookingStatus.CancelledByStore) people.Add(b.HostId);
            foreach (var p in people.Distinct())
                await NotifyAsync(p, "Tavolo annullato",
                    b.Status == TableBookingStatus.CancelledByStore
                        ? $"{b.Store.Name} ha annullato la prenotazione di {b.Table.Name} ({when})."
                        : $"La prenotazione di {b.Table.Name} da {b.Store.Name} ({when}) è stata annullata da chi l'aveva fatta.",
                    b.StoreId, "StoreTables");
            await BroadcastAsync(b.StoreId);
        }

        // ------------------------------------------------------------------ Lavoro periodico

        /// <summary>Richieste in attesa oltre il tempo: diventano accettate, con notifica a entrambi. Restituisce quante.</summary>
        public async Task<int> FinalizeAutoAcceptedAsync(DateTime nowUtc, CancellationToken ct = default)
        {
            var limit = nowUtc - TableBookingRules.AutoAcceptAfter;
            var due = await _db.TableBookingSeats
                .Where(s => s.Status == TableSeatStatus.Pending && s.Booking.Status == TableBookingStatus.Active
                    && (s.CreatedAt <= limit || s.Booking.StartsAt <= nowUtc))
                .Include(s => s.User).Include(s => s.Booking).ThenInclude(b => b.Table).Include(s => s.Booking).ThenInclude(b => b.Store)
                .Take(500).ToListAsync(ct);
            foreach (var s in due)
            {
                s.Status = TableSeatStatus.Accepted;
                s.AutoAccepted = true;
                s.DecidedAt = nowUtc;
            }
            if (due.Count == 0) return 0;
            await _db.SaveChangesAsync(ct);
            foreach (var s in due)
            {
                var b = s.Booking;
                var when = TimeZones.FormatWhen(b.StartsAt, null);
                await NotifyAsync(s.UserId, "Sei al tavolo",
                    $"La tua richiesta per {b.Table.Name} da {b.Store.Name} ({when}) è stata accettata.", b.StoreId, "StoreTables");
                await NotifyAsync(b.HostId, "Richiesta accettata in automatico",
                    $"@{s.User.Username} si è unito a {b.Table.Name} ({when}): non avevi risposto entro un'ora.", b.StoreId, "StoreTables");
            }
            foreach (var storeId in due.Select(s => s.Booking.StoreId).Distinct()) await BroadcastAsync(storeId);
            return due.Count;
        }

        // ------------------------------------------------------------------ Utilità

        private async Task NotifyAsync(int userId, string title, string body, int storeId, string refType)
        {
            try
            {
                await _notifications.SendAsync(userId, NotificationType.PlayTables, title, body, storeId, refType);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Notifica dei tavoli non inviata a {UserId}", userId);
            }
        }

        private async Task BroadcastAsync(int storeId)
        {
            if (_hub == null) return;
            try
            {
                await _hub.Clients.Group(GroupName(storeId)).SendAsync("StoreTablesChanged", storeId);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Aggiornamento in tempo reale dei tavoli non inviato per il negozio {StoreId}", storeId);
            }
        }
    }
}
