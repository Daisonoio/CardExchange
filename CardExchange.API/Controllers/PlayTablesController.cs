using System.Globalization;
using System.Security.Claims;
using CardExchange.API.Services.Stores;
using CardExchange.Core.Rules;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CardExchange.API.Controllers
{
    /// <summary>Tavoli da gioco dei negozi: gestione (titolare), prenotazioni e richieste di unirsi (collezionisti).</summary>
    [ApiController]
    [Authorize]
    public class PlayTablesController : ControllerBase
    {
        private readonly PlayTableService _tables;

        public PlayTablesController(PlayTableService tables) => _tables = tables;

        public record SaveTablesRequest(List<TableInput> Tables);
        public record CreateBookingRequest(int TableId, string Date, string Start, int DurationMinutes, int? GameId, string? Format, int PartySize, bool OpenToOthers);
        public record DecideRequest(bool Accept);

        private async Task<IActionResult> Run(Func<Task<IActionResult>> action)
        {
            try
            {
                return await action();
            }
            catch (PlayTableException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        /// <summary>Tavoli e prenotazioni di un giorno (ora italiana); senza data, oggi.</summary>
        [HttpGet("api/stores/{storeId:int}/tables")]
        public Task<IActionResult> Day(int storeId, [FromQuery] string? date) => Run(async () =>
        {
            var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, TimeZones.Italy));
            var day = date != null && DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : today;
            if (day < today.AddDays(-1) || day > today.AddDays(TableBookingRules.MaxDaysAhead))
                return BadRequest(new { message = $"Si possono vedere i tavoli da oggi a {TableBookingRules.MaxDaysAhead} giorni" });
            return Ok(await _tables.DayAsync(storeId, day, CurrentUserId(), DateTime.UtcNow));
        });

        /// <summary>Il titolare salva l'elenco dei tavoli (aggiunge, modifica, toglie).</summary>
        [HttpPut("api/stores/{storeId:int}/tables")]
        [CardExchange.API.Services.Metrics.TrackFeature("store.tables.save")]
        public Task<IActionResult> Save(int storeId, [FromBody] SaveTablesRequest request) => Run(async () =>
            Ok((await _tables.SaveTablesAsync(storeId, CurrentUserId(), request.Tables ?? new(), DateTime.UtcNow))
                .Select(t => new { id = t.Id, name = t.Name, seats = t.Seats })));

        [HttpPost("api/stores/{storeId:int}/tables/bookings")]
        [CardExchange.API.Services.Metrics.TrackFeature("table.book")]
        public Task<IActionResult> Book(int storeId, [FromBody] CreateBookingRequest r) => Run(async () =>
        {
            if (!DateOnly.TryParseExact(r.Date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
                || !TimeOnly.TryParseExact(r.Start, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var start))
                return BadRequest(new { message = "Data o orario non validi" });
            var b = await _tables.CreateBookingAsync(storeId, CurrentUserId(),
                new BookingInput(r.TableId, date, start, r.DurationMinutes, r.GameId, r.Format, r.PartySize, r.OpenToOthers), DateTime.UtcNow);
            return Ok(new { id = b.Id });
        });

        [HttpPost("api/tables/bookings/{bookingId:int}/join")]
        [CardExchange.API.Services.Metrics.TrackFeature("table.join")]
        public Task<IActionResult> Join(int bookingId) => Run(async () =>
        {
            var seat = await _tables.JoinAsync(bookingId, CurrentUserId(), DateTime.UtcNow);
            return Ok(new { seatId = seat.Id });
        });

        [HttpPost("api/tables/bookings/{bookingId:int}/leave")]
        public Task<IActionResult> Leave(int bookingId) => Run(async () =>
        {
            await _tables.LeaveAsync(bookingId, CurrentUserId(), DateTime.UtcNow);
            return NoContent();
        });

        /// <summary>Annulla: chi ha prenotato o il titolare del negozio.</summary>
        [HttpPost("api/tables/bookings/{bookingId:int}/cancel")]
        public Task<IActionResult> Cancel(int bookingId) => Run(async () =>
        {
            await _tables.CancelBookingAsync(bookingId, CurrentUserId(), DateTime.UtcNow);
            return NoContent();
        });

        /// <summary>Chi ha prenotato accetta o rifiuta una richiesta di unirsi.</summary>
        [HttpPost("api/tables/seats/{seatId:int}/decide")]
        public Task<IActionResult> Decide(int seatId, [FromBody] DecideRequest r) => Run(async () =>
        {
            await _tables.DecideAsync(seatId, CurrentUserId(), r.Accept, DateTime.UtcNow);
            return NoContent();
        });

        /// <summary>I miei tavoli in programma (organizzati o a cui partecipo).</summary>
        [HttpGet("api/tables/mine")]
        public async Task<IActionResult> Mine() => Ok(await _tables.MineAsync(CurrentUserId(), DateTime.UtcNow));

        private int CurrentUserId() =>
            int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id) ? id : 0;
    }
}
