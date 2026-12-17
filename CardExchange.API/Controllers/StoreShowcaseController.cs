using System.Globalization;
using System.Net;
using System.Security.Claims;
using System.Text;
using CardExchange.API.Configuration;
using CardExchange.API.Services.Catalog.Bulk;
using CardExchange.API.Services.Legal;
using CardExchange.API.Services.Stores;
using CardExchange.Core.Rules;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace CardExchange.API.Controllers
{
    /// <summary>
    /// Vetrina del negozio: gestione (titolare), pagina pubblica senza accesso (/vetrina/{slug}) e riquadro HTML da incorporare
    /// nel sito del negozio. Il riquadro non usa cookie né script: il negozio non deve cambiare il suo banner dei cookie.
    /// </summary>
    [ApiController]
    [Authorize]
    public class StoreShowcaseController : ControllerBase
    {
        private readonly StoreShowcaseService _showcases;

        public StoreShowcaseController(StoreShowcaseService showcases) => _showcases = showcases;

        public record SaveRequest(string? Slug, string? DisplayName, string? Bio, List<int>? FeaturedCardIds);

        private int Me => int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id) ? id : 0;

        private async Task<IActionResult> Run(Func<Task<IActionResult>> action)
        {
            try
            {
                return await action();
            }
            catch (ShowcaseException ex)
            {
                return StatusCode(ex.Status, new { message = ex.Message });
            }
        }

        [HttpGet("api/stores/{storeId:int}/showcase")]
        public Task<IActionResult> Mine(int storeId) => Run(async () =>
        {
            var (showcase, slug, name, featured, cards) = await _showcases.ForOwnerAsync(storeId, Me);
            return Ok(new { exists = showcase != null, slug, displayName = name, bio = showcase?.Bio, featuredCardIds = featured, maxFeatured = StoreShowcaseService.MaxFeatured, cards });
        });

        [HttpPut("api/stores/{storeId:int}/showcase")]
        [CardExchange.API.Services.Metrics.TrackFeature("store.showcase.save")]
        public Task<IActionResult> Save(int storeId, [FromBody] SaveRequest r) => Run(async () =>
        {
            var s = await _showcases.SaveAsync(storeId, Me, r.Slug, r.DisplayName, r.Bio, r.FeaturedCardIds);
            return Ok(new { message = "Vetrina salvata", slug = s.Slug });
        });

        [HttpGet("api/stores/{storeId:int}/showcase/stats")]
        public Task<IActionResult> Stats(int storeId) => Run(async () => Ok(await _showcases.StatsAsync(storeId, Me, DateTime.UtcNow)));

        /// <summary>Vetrina pubblica (dati). count=false per l'anteprima del titolare, che non conta come visualizzazione.</summary>
        [HttpGet("api/public/vetrina/{slug}")]
        [AllowAnonymous]
        public async Task<IActionResult> Public(string slug, [FromQuery] bool count = true)
        {
            var result = await _showcases.PublicAsync(slug, DateTime.UtcNow);
            if (result == null) return NotFound(new { message = "Vetrina non trovata" });
            if (count) await _showcases.RecordAsync(result.Value.ShowcaseId, view: true, click: false, DateTime.UtcNow);
            return Ok(result.Value.View);
        }

        /// <summary>Clic su "Prenota e ritira" (dalla pagina pubblica o dal riquadro sul sito del negozio).</summary>
        [HttpPost("api/public/vetrina/{slug}/click")]
        [AllowAnonymous]
        public async Task<IActionResult> Click(string slug)
        {
            var result = await _showcases.PublicAsync(slug, DateTime.UtcNow);
            if (result == null) return NotFound(new { message = "Vetrina non trovata" });
            await _showcases.RecordAsync(result.Value.ShowcaseId, view: false, click: true, DateTime.UtcNow);
            return NoContent();
        }

        /// <summary>
        /// Riquadro da incorporare nel sito del negozio (iframe): HTML autonomo, senza script e senza cookie.
        /// "Prenota e ritira" apre CardExchange in una nuova scheda. theme=dark per i siti scuri; lang=en per l'inglese.
        /// </summary>
        [HttpGet("api/public/vetrina/{slug}/embed")]
        [AllowAnonymous]
        public async Task<IActionResult> Embed(string slug, [FromQuery] string? theme, [FromQuery] string? lang,
            [FromServices] IOptions<EmailSettings> email, [FromServices] LegalTextService legal, [FromServices] CatalogBulkSync sync)
        {
            // Solo questa risposta si può mostrare dentro altri siti
            Response.Headers.Remove("X-Frame-Options");
            Response.Headers["Content-Security-Policy"] = "default-src 'none'; img-src https: data:; style-src 'unsafe-inline'; base-uri 'none'; form-action 'none'; frame-ancestors *";
            Response.Headers["Cache-Control"] = "no-store";

            var language = LegalTextService.Normalize(lang ?? Request.Headers.AcceptLanguage.ToString());
            var en = language == "en";
            var result = await _showcases.PublicAsync(slug, DateTime.UtcNow);
            if (result == null)
                return Content(Page(en ? "Showcase not found" : "Vetrina non trovata", "", theme), "text/html; charset=utf-8");
            var (v, showcaseId) = result.Value;
            await _showcases.RecordAsync(showcaseId, view: true, click: false, DateTime.UtcNow);

            var app = email.Value.FrontendBaseUrl.TrimEnd('/');
            var culture = CultureInfo.GetCultureInfo(en ? "en-GB" : "it-IT");
            static string H(string? s) => WebUtility.HtmlEncode(s ?? "");
            var notice = (await legal.GetAsync("price-notice", language))?.Body;
            var syncStatus = await sync.StatusAsync();
            var times = syncStatus.Where(g => g.LastSuccessAt != null).Select(g => g.LastSuccessAt!.Value).ToList();
            var updated = times.Count > 0 ? TimeZones.ToLocal(times.Min(), null).ToString(en ? "d MMM, HH:mm" : "d MMM, HH:mm", culture) : null;

            var sb = new StringBuilder();
            sb.Append("<header><div><strong>").Append(H(v.DisplayName)).Append("</strong>");
            // Il nome del negozio si ripete solo se la vetrina ha un nome diverso
            if (v.StoreCity != null)
                sb.Append("<span>").Append(v.StoreName == v.DisplayName ? H(v.StoreCity) : H(v.StoreName) + " · " + H(v.StoreCity)).Append("</span>");
            sb.Append("</div><a class=\"brand\" href=\"").Append(H($"{app}/vetrina/{v.Slug}")).Append("\" target=\"_blank\" rel=\"noopener\">CardExchange</a></header>");
            if (v.ShowsLatest && v.Cards.Count > 0) sb.Append("<p class=\"hint\">").Append(en ? "Latest arrivals" : "Ultime arrivate").Append("</p>");
            if (v.Cards.Count == 0)
                sb.Append("<p class=\"empty\">").Append(en ? "No cards available right now." : "Nessuna carta disponibile in questo momento.").Append("</p>");
            sb.Append("<ul>");
            foreach (var c in v.Cards)
            {
                var reserve = v.Kind == "store" && v.AcceptsReservations
                    ? $"{app}/vetrina/{v.Slug}/prenota/{c.Id}"
                    : $"{app}/vetrina/{v.Slug}";
                sb.Append("<li><a href=\"").Append(H(reserve)).Append("\" target=\"_blank\" rel=\"noopener\">");
                sb.Append(c.ImageUrl != null ? $"<img src=\"{H(c.ImageUrl)}\" alt=\"\" loading=\"lazy\">" : "<span class=\"ph\"></span>");
                sb.Append("<b>").Append(H(c.Name)).Append("</b><small>").Append(H(c.SetName)).Append(" · ").Append(H(Condition(c.Condition, en))).Append("</small>");
                if (c.PriceEur is { } price) sb.Append("<em>").Append(H(price.ToString("C", culture))).Append("</em>");
                sb.Append("<span class=\"btn\">").Append(v.Kind == "store" && v.AcceptsReservations ? (en ? "Reserve &amp; pick up" : "Prenota e ritira") : (en ? "View" : "Vedi")).Append("</span>");
                sb.Append("</a></li>");
            }
            sb.Append("</ul><footer>");
            if (!string.IsNullOrWhiteSpace(notice))
            {
                sb.Append("<p>").Append(H(notice.Trim()));
                if (updated != null) sb.Append(' ').Append(en ? "Prices last updated: " : "Ultimo aggiornamento dei prezzi: ").Append(H(updated)).Append('.');
                sb.Append("</p>");
            }
            sb.Append("<p><a href=\"").Append(H($"{app}/vetrina/{v.Slug}")).Append("\" target=\"_blank\" rel=\"noopener\">")
              .Append(en ? $"All {v.TotalAvailable} available cards" : $"Tutte le {v.TotalAvailable} carte disponibili").Append("</a>");
            if (v.StoreId != null)
                sb.Append(" · <a href=\"").Append(H($"{app}/stores/{v.StoreId}")).Append("\" target=\"_blank\" rel=\"noopener\">")
                  .Append(en ? "Can't find a card? Get notified when it arrives" : "Non trovi una carta? Avvisami quando arriva").Append("</a>");
            sb.Append("</p></footer>");
            return Content(Page(v.DisplayName, sb.ToString(), theme), "text/html; charset=utf-8");
        }

        /// <summary>Condizione come nell'app: "NearMint" → "Near Mint" (nomi internazionali, uguali in italiano e inglese).</summary>
        private static string Condition(string c, bool en) => System.Text.RegularExpressions.Regex.Replace(c, "(?<=[a-z])(?=[A-Z])", " ");

        private static string Page(string title, string body, string? theme)
        {
            var dark = string.Equals(theme, "dark", StringComparison.OrdinalIgnoreCase);
            var (bg, fg, muted, card, line) = dark
                ? ("#0b1424", "#f1f4fa", "#9aa7bd", "#14213d", "#24365a")
                : ("#ffffff", "#14213d", "#5b6576", "#f6f7fb", "#e2e6ee");
            return $$"""
<!doctype html><html><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<meta name="robots" content="noindex"><title>{{WebUtility.HtmlEncode(title)}}</title>
<style>
*{box-sizing:border-box}body{margin:0;padding:12px;font:14px/1.4 system-ui,-apple-system,Segoe UI,Roboto,sans-serif;background:{{bg}};color:{{fg}}}
header{display:flex;justify-content:space-between;align-items:center;gap:8px;margin-bottom:10px}header strong{display:block;font-size:16px}header span{font-size:12px;color:{{muted}}}
a{color:inherit}.brand{font-size:12px;font-weight:700;color:#d99a00;text-decoration:none;white-space:nowrap}
.hint,.empty{font-size:12px;color:{{muted}};margin:4px 0 8px}
ul{list-style:none;margin:0;padding:0;display:grid;grid-template-columns:repeat(auto-fill,minmax(140px,1fr));gap:10px}
li a{display:flex;flex-direction:column;gap:2px;height:100%;padding:8px;border:1px solid {{line}};border-radius:12px;background:{{card}};text-decoration:none}
li img,.ph{width:100%;aspect-ratio:63/88;object-fit:cover;border-radius:8px;background:{{line}};display:block}
li b{margin-top:6px;font-size:13px;overflow:hidden;text-overflow:ellipsis;white-space:nowrap}li small{font-size:11px;color:{{muted}};overflow:hidden;text-overflow:ellipsis;white-space:nowrap}
li em{font-style:normal;font-weight:700;margin-top:2px}.btn{display:block;text-align:center;margin-top:auto;padding:7px 6px;border-radius:999px;background:#f5b82e;color:#14213d;font-weight:700;font-size:12px}
footer{margin-top:12px;font-size:11px;color:{{muted}}}footer a{font-weight:600}
</style></head><body>{{body}}</body></html>
""";
        }
    }
}
