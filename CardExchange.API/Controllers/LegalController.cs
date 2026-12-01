using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using CardExchange.API.Services.Legal;
using CardExchange.Core.Entities;
using CardExchange.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CardExchange.API.Controllers
{
    /// <summary>Documenti legali (pubblici), accettazione dei termini aggiornati e gestione dei testi (amministratori).</summary>
    [ApiController]
    public class LegalController : ControllerBase
    {
        private readonly ApplicationDbContext _db;
        private readonly LegalTextService _legal;
        private readonly ILogger<LegalController> _logger;

        public LegalController(ApplicationDbContext db, LegalTextService legal, ILogger<LegalController> logger)
        {
            _db = db;
            _legal = legal;
            _logger = logger;
        }

        private string Lang(string? lang) => LegalTextService.Normalize(lang ?? Request.Headers.AcceptLanguage.ToString());
        private int Me => int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id) ? id : 0;

        // ---------------- Pubblico ----------------

        [HttpGet("api/legal")]
        [AllowAnonymous]
        public async Task<IActionResult> List([FromQuery] string? lang) => Ok(await _legal.ListAsync(Lang(lang)));

        [HttpGet("api/legal/{key}")]
        [AllowAnonymous]
        public async Task<IActionResult> Get(string key, [FromQuery] string? lang)
        {
            var doc = await _legal.GetAsync(key, Lang(lang));
            return doc == null ? NotFound(new { message = "Documento non trovato" }) : Ok(doc);
        }

        // ---------------- Termini aggiornati ----------------

        /// <summary>L'utente deve accettare la versione corrente dei termini d'uso?</summary>
        [HttpGet("api/legal/terms-status")]
        [Authorize]
        public async Task<IActionResult> TermsStatus()
        {
            var current = await _legal.CurrentTermsVersionAsync();
            var accepted = await _db.Users.Where(u => u.Id == Me).Select(u => u.TermsVersion).FirstOrDefaultAsync();
            return Ok(new { required = accepted != current, currentVersion = current, acceptedVersion = accepted });
        }

        [HttpPost("api/legal/accept-terms")]
        [Authorize]
        public async Task<IActionResult> AcceptTerms()
        {
            var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == Me);
            if (user == null) return Unauthorized();
            user.TermsVersion = await _legal.CurrentTermsVersionAsync();
            user.TermsAcceptedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
            return Ok(new { acceptedVersion = user.TermsVersion, acceptedAt = user.TermsAcceptedAt });
        }

        // ---------------- Amministrazione ----------------

        public record UpdateTextRequest([Required, MaxLength(200)] string Title, string Body, bool IsPublished, bool ShowInFooter, int SortOrder);
        public record CreateTextRequest(
            [Required, MaxLength(64), RegularExpression(@"^[a-z0-9][a-z0-9._-]*$")] string Key,
            [Required, RegularExpression("^(it|en)$")] string Language,
            [Required, RegularExpression("^(document|value|snippet)$")] string Kind,
            [Required, MaxLength(200)] string Title, string Body,
            [Required, MaxLength(20)] string Version,
            bool IsPublished, bool ShowInFooter, bool RequiresAcceptance, int SortOrder);

        /// <summary>Tutti i testi, versioni precedenti e bozze comprese.</summary>
        [HttpGet("api/admin/legal-texts")]
        [Authorize(Roles = "Admin,SuperAdmin")]
        public async Task<IActionResult> AdminList() =>
            Ok(await _db.LegalTexts.AsNoTracking().OrderBy(t => t.Kind).ThenBy(t => t.SortOrder).ThenBy(t => t.Key).ThenBy(t => t.Language).ThenByDescending(t => t.UpdatedAt).ToListAsync());

        /// <summary>Correzione di una versione esistente (stesso numero di versione).</summary>
        [HttpPut("api/admin/legal-texts/{id:int}")]
        [Authorize(Roles = "Admin,SuperAdmin")]
        public async Task<IActionResult> Update(int id, [FromBody] UpdateTextRequest request)
        {
            var row = await _db.LegalTexts.FirstOrDefaultAsync(t => t.Id == id);
            if (row == null) return NotFound(new { message = "Testo non trovato" });
            row.Title = request.Title.Trim();
            row.Body = request.Body ?? string.Empty;
            row.IsPublished = request.IsPublished;
            row.ShowInFooter = request.ShowInFooter;
            row.SortOrder = request.SortOrder;
            row.UpdatedAt = DateTime.UtcNow;
            row.UpdatedById = Me;
            await _db.SaveChangesAsync();
            _legal.Invalidate();
            _logger.LogInformation("Testo legale {Key}/{Language} v{Version} modificato da {UserId}", row.Key, row.Language, row.Version, Me);
            return Ok(row);
        }

        /// <summary>Nuova versione di un documento (le precedenti restano) o nuovo testo.</summary>
        [HttpPost("api/admin/legal-texts")]
        [Authorize(Roles = "Admin,SuperAdmin")]
        public async Task<IActionResult> Create([FromBody] CreateTextRequest request)
        {
            var key = request.Key.Trim().ToLowerInvariant();
            var version = request.Version.Trim();
            if (await _db.LegalTexts.AnyAsync(t => t.Key == key && t.Language == request.Language && t.Version == version))
                return BadRequest(new { message = "Esiste già questa versione: cambia il numero di versione o modifica quella esistente" });
            var row = new LegalText
            {
                Key = key, Language = request.Language, Kind = request.Kind, Title = request.Title.Trim(), Body = request.Body ?? string.Empty,
                Version = version, IsPublished = request.IsPublished, ShowInFooter = request.ShowInFooter,
                RequiresAcceptance = request.RequiresAcceptance, SortOrder = request.SortOrder,
                UpdatedAt = DateTime.UtcNow, UpdatedById = Me
            };
            _db.LegalTexts.Add(row);
            await _db.SaveChangesAsync();
            _legal.Invalidate();
            _logger.LogInformation("Nuovo testo legale {Key}/{Language} v{Version} da {UserId}", key, row.Language, version, Me);
            return Ok(row);
        }
    }
}
