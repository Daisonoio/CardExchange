using System.Text.RegularExpressions;
using CardExchange.API.Services.Maps;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace CardExchange.API.Controllers
{
    /// <summary>
    /// Mappe e ricerca indirizzi: il browser chiede a noi, noi al fornitore (con le risposte salvate e un ritmo
    /// rispettoso). Anche senza accesso, perché servono all'iscrizione; con un limite per indirizzo IP.
    /// </summary>
    [ApiController]
    [Route("api/geo")]
    [AllowAnonymous]
    public partial class GeoController : ControllerBase
    {
        private readonly GeocodingProxy _proxy;
        private readonly MapsOptions _options;

        public GeoController(GeocodingProxy proxy, IOptions<MapsOptions> options)
        {
            _proxy = proxy;
            _options = options.Value;
        }

        [GeneratedRegex("^[a-z]{2}(,[a-z]{2}){0,4}$")]
        private static partial Regex CountryCodes();

        /// <summary>Fornitore delle tile della mappa (configurabile senza toccare il frontend).</summary>
        [HttpGet("config")]
        [ResponseCache(Duration = 3600)]
        public IActionResult Config() => Ok(new { tileUrl = _options.TileUrl, attribution = _options.TileAttribution, maxZoom = _options.MaxZoom });

        /// <summary>Ricerca di un luogo (formato Nominatim). Si usa quando l'utente preme "Cerca", mai mentre scrive.</summary>
        [HttpGet("search")]
        public async Task<IActionResult> Search([FromQuery] string q, [FromQuery] string? countrycodes = null, [FromQuery] int limit = 5,
            [FromQuery] string? lang = null, CancellationToken ct = default)
        {
            q = q?.Trim() ?? string.Empty;
            if (q.Length < 2 || q.Length > 200) return BadRequest(new { message = "Scrivi almeno 2 caratteri" });
            countrycodes = countrycodes?.Trim().ToLowerInvariant();
            if (!string.IsNullOrEmpty(countrycodes) && !CountryCodes().IsMatch(countrycodes)) return BadRequest(new { message = "Paese non valido" });
            if (_proxy.IsThrottled(ClientKey(), DateTime.UtcNow)) return Throttled();
            var result = await _proxy.SearchAsync(q, countrycodes, Math.Clamp(limit, 1, 10), Language(lang), ct);
            return result.StatusCode == 200
                ? Content(result.Json, "application/json")
                : StatusCode(result.StatusCode, new { message = "La ricerca indirizzi non risponde, riprova tra poco." });
        }

        /// <summary>Luogo di una posizione (formato Nominatim). zoom 10–12 = città, 18 = indirizzo.</summary>
        [HttpGet("reverse")]
        public async Task<IActionResult> Reverse([FromQuery] double lat, [FromQuery] double lon, [FromQuery] int zoom = 18,
            [FromQuery] string? lang = null, CancellationToken ct = default)
        {
            if (lat is < -90 or > 90 || lon is < -180 or > 180) return BadRequest(new { message = "Posizione non valida" });
            if (_proxy.IsThrottled(ClientKey(), DateTime.UtcNow)) return Throttled();
            var result = await _proxy.ReverseAsync(lat, lon, Math.Clamp(zoom, 3, 18), Language(lang), ct);
            return result.StatusCode == 200
                ? Content(result.Json, "application/json")
                : StatusCode(result.StatusCode, new { message = "La ricerca indirizzi non risponde, riprova tra poco." });
        }

        private IActionResult Throttled() => StatusCode(StatusCodes.Status429TooManyRequests, new { message = "Troppe ricerche in poco tempo, riprova tra un minuto." });

        private string? ClientKey() => HttpContext?.Connection.RemoteIpAddress?.ToString();

        private string Language(string? lang)
        {
            var l = (lang ?? Request?.Headers.AcceptLanguage.ToString() ?? "it").Trim().ToLowerInvariant();
            return l.StartsWith("en") ? "en" : "it";
        }
    }
}
