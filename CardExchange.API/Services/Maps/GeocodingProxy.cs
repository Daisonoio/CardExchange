using System.Globalization;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace CardExchange.API.Services.Maps
{
    /// <summary>
    /// Mappe e ricerca indirizzi (sezione "Maps"). I valori predefiniti usano i server gratuiti di OpenStreetMap,
    /// che non ammettono uso intenso né autocompletamento: per il lancio pubblico si indica qui un fornitore
    /// commerciale compatibile (stesso formato di Nominatim per la ricerca, es. LocationIQ; tile raster per la mappa).
    /// </summary>
    public class MapsOptions
    {
        public const string Section = "Maps";
        /// <summary>Modello delle tile per Leaflet ({z}/{x}/{y}); può contenere la chiave del fornitore (limitata al dominio).</summary>
        public string TileUrl { get; set; } = "https://tile.openstreetmap.org/{z}/{x}/{y}.png";
        public string TileAttribution { get; set; } = "&copy; <a href=\"https://www.openstreetmap.org/copyright\">OpenStreetMap</a>";
        public int MaxZoom { get; set; } = 19;
        /// <summary>Servizio di ricerca indirizzi in formato Nominatim (search/reverse).</summary>
        public string GeocodingBaseUrl { get; set; } = "https://nominatim.openstreetmap.org/";
        /// <summary>Chiave del fornitore (non va mai al browser) e nome del parametro con cui si passa.</summary>
        public string? GeocodingApiKey { get; set; }
        public string GeocodingKeyParam { get; set; } = "key";
        /// <summary>Pausa minima tra due richieste al fornitore, per tutta l'app (Nominatim: 1 al secondo).</summary>
        public int MinIntervalMs { get; set; } = 1100;
        /// <summary>Contatto da indicare a Nominatim (consigliato dalla loro policy). Mai mostrato agli utenti.</summary>
        public string? ContactEmail { get; set; }
        /// <summary>Ricerche per indirizzo IP al minuto, contro gli abusi.</summary>
        public int PerClientPerMinute { get; set; } = 20;
    }

    public record GeoResult(int StatusCode, string Json);

    /// <summary>
    /// Ricerca indirizzi e geocodifica inversa passando dal nostro server: risposte salvate in memoria (la stessa
    /// ricerca si chiede una volta sola), al massimo una richiesta al secondo verso il fornitore per tutta l'app,
    /// un limite per utente contro gli abusi. Il browser non contatta più il fornitore (né gli passa il proprio IP).
    /// </summary>
    public class GeocodingProxy
    {
        public const string HttpClientName = "geocoding";
        public static readonly TimeSpan CacheFor = TimeSpan.FromDays(30);
        private static readonly SemaphoreSlim Gate = new(1, 1);
        private static DateTime _last = DateTime.MinValue;

        private readonly IHttpClientFactory _http;
        private readonly IMemoryCache _cache;
        private readonly MapsOptions _options;
        private readonly ILogger<GeocodingProxy> _logger;

        public GeocodingProxy(IHttpClientFactory http, IMemoryCache cache, IOptions<MapsOptions> options, ILogger<GeocodingProxy> logger)
        {
            _http = http;
            _cache = cache;
            _options = options.Value;
            _logger = logger;
        }

        /// <summary>true se il client ha superato le ricerche consentite in questo minuto.</summary>
        public bool IsThrottled(string? clientKey, DateTime nowUtc)
        {
            var key = $"geo:rate:{clientKey ?? "anon"}:{nowUtc:yyyyMMddHHmm}";
            var count = _cache.GetOrCreate(key, e => { e.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(2); return new int[1]; })!;
            return Interlocked.Increment(ref count[0]) > Math.Max(1, _options.PerClientPerMinute);
        }

        public Task<GeoResult> SearchAsync(string query, string? countryCodes, int limit, string language, CancellationToken ct)
        {
            var q = string.Join(' ', query.Split(' ', StringSplitOptions.RemoveEmptyEntries));
            var args = new Dictionary<string, string?>
            {
                ["q"] = q, ["format"] = "json", ["addressdetails"] = "1", ["limit"] = limit.ToString(CultureInfo.InvariantCulture),
                ["countrycodes"] = string.IsNullOrWhiteSpace(countryCodes) ? null : countryCodes, ["accept-language"] = language
            };
            return GetAsync("search", args, $"geo:s:{language}:{countryCodes}:{limit}:{q.ToLowerInvariant()}", ct);
        }

        /// <summary>Coordinate arrotondate a 4 decimali (circa 10 m): più risposte riusate, meno precisione inviata.</summary>
        public Task<GeoResult> ReverseAsync(double latitude, double longitude, int zoom, string language, CancellationToken ct)
        {
            var lat = Math.Round(latitude, 4).ToString("0.####", CultureInfo.InvariantCulture);
            var lon = Math.Round(longitude, 4).ToString("0.####", CultureInfo.InvariantCulture);
            var args = new Dictionary<string, string?>
            {
                ["lat"] = lat, ["lon"] = lon, ["zoom"] = zoom.ToString(CultureInfo.InvariantCulture),
                ["format"] = "json", ["addressdetails"] = "1", ["accept-language"] = language
            };
            return GetAsync("reverse", args, $"geo:r:{language}:{zoom}:{lat}:{lon}", ct);
        }

        private async Task<GeoResult> GetAsync(string path, Dictionary<string, string?> args, string cacheKey, CancellationToken ct)
        {
            if (_cache.TryGetValue(cacheKey, out GeoResult? cached) && cached != null) return cached;

            if (!string.IsNullOrEmpty(_options.GeocodingApiKey)) args[_options.GeocodingKeyParam] = _options.GeocodingApiKey;
            if (!string.IsNullOrEmpty(_options.ContactEmail)) args["email"] = _options.ContactEmail;
            var url = _options.GeocodingBaseUrl.TrimEnd('/') + "/" + path + "?" + string.Join("&",
                args.Where(a => a.Value != null).Select(a => $"{a.Key}={Uri.EscapeDataString(a.Value!)}"));

            await Gate.WaitAsync(ct);
            try
            {
                // Una ricerca uguale arrivata mentre si aspettava il turno è già in memoria
                if (_cache.TryGetValue(cacheKey, out cached) && cached != null) return cached;
                var wait = TimeSpan.FromMilliseconds(_options.MinIntervalMs) - (DateTime.UtcNow - _last);
                if (wait > TimeSpan.Zero) await Task.Delay(wait, ct);
                _last = DateTime.UtcNow;

                using var response = await _http.CreateClient(HttpClientName).GetAsync(url, ct);
                var json = await response.Content.ReadAsStringAsync(ct);
                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogWarning("Ricerca indirizzi {Path} -> {Status}", path, (int)response.StatusCode);
                    return new GeoResult(StatusCodes.Status502BadGateway, "[]");
                }
                var result = new GeoResult(StatusCodes.Status200OK, json);
                _cache.Set(cacheKey, result, CacheFor);
                return result;
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
            {
                _logger.LogWarning(ex, "Ricerca indirizzi {Path} non riuscita", path);
                return new GeoResult(StatusCodes.Status502BadGateway, "[]");
            }
            finally
            {
                Gate.Release();
            }
        }
    }
}
