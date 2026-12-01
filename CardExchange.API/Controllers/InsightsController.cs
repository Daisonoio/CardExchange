using System.Security.Claims;
using CardExchange.API.Services.Insights;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CardExchange.API.Controllers
{
    /// <summary>"I miei risultati": numeri per ogni ruolo dell'utente (collezionista, venditore, negozio, organizzatore).</summary>
    [ApiController]
    [Authorize]
    public class InsightsController : ControllerBase
    {
        private readonly RoleInsights _insights;
        public InsightsController(RoleInsights insights) => _insights = insights;

        [HttpGet("api/me/insights")]
        public async Task<IActionResult> Get([FromQuery] int days = 30, CancellationToken ct = default)
        {
            var me = int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id) ? id : 0;
            if (me == 0) return Unauthorized();
            days = days switch { <= 30 => 30, <= 90 => 90, _ => 365 };
            return Ok(new { days, minPeople = RoleInsights.MinPeople, sections = await _insights.ComputeAsync(me, days, DateTime.UtcNow, ct) });
        }
    }
}
