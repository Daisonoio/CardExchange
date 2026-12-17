using CardExchange.API.Services.Metrics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CardExchange.API.Controllers
{
    /// <summary>Uso delle funzioni (solo amministrazione): persone e usi per funzione, confronto col periodo prima, negozi che le usano.</summary>
    [ApiController]
    [Authorize(Roles = "Admin,SuperAdmin")]
    public class AdminFeaturesController : ControllerBase
    {
        [HttpGet("api/admin/features")]
        public async Task<IActionResult> Get([FromServices] FeatureUsageReport report, [FromQuery] int days = 30)
        {
            days = Math.Clamp(days, 7, 90);
            return Ok(new { days, features = await report.BuildAsync(DateTime.UtcNow, days, HttpContext.RequestAborted) });
        }
    }
}
