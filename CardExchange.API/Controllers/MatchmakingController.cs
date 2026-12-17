using CardExchange.API.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CardExchange.API.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class MatchmakingController : ControllerBase
    {
        private readonly IMatchmakingService _matchmakingService;
        private readonly ILogger<MatchmakingController> _logger;

        public MatchmakingController(
            IMatchmakingService matchmakingService,
            ILogger<MatchmakingController> logger)
        {
            _matchmakingService = matchmakingService;
            _logger = logger;
        }

        /// <summary>
        /// Trova match intelligenti per scambi basati su wishlist bidirezionale e vicinanza
        /// </summary>
        [HttpGet]
        [CardExchange.API.Services.Metrics.TrackFeature("matchmaking.view")]
        public async Task<ActionResult> GetMatches(
            [FromQuery] int? radiusKm = null,
            [FromQuery] double? latitude = null,
            [FromQuery] double? longitude = null,
            [FromQuery] int? gameId = null,
            [FromQuery] int limit = 50,
            [FromQuery] bool mutualOnly = false)
        {
            try
            {
                var userId = GetCurrentUserId();
                if (userId == 0) return Unauthorized();

                var matches = await _matchmakingService.FindMatchesAsync(userId, radiusKm, latitude, longitude, gameId);
                var all = matches.ToList();
                var mutualCount = all.Count(m => m.IsMutual);
                // I migliori N: con migliaia di match la risposta intera pesava diversi MB
                limit = Math.Clamp(limit, 1, 200);
                var filtered = mutualOnly ? all.Where(m => m.IsMutual).ToList() : all;
                var matchList = filtered.Take(limit).ToList();

                return Ok(new
                {
                    totalMatches = all.Count,
                    mutualMatches = mutualCount,
                    hasMore = filtered.Count > matchList.Count,
                    matches = matchList.Select(m => new
                    {
                        m.UserId,
                        m.Username,
                        m.AvatarUrl,
                        m.ReputationScore,
                        m.TotalTradesCompleted,
                        m.City,
                        m.Province,
                        m.DistanceKm,
                        m.Score,
                        m.MutualCardCount,
                        m.IsMutual,
                        m.PlanBadge,
                        theyHaveIWant = m.TheyHaveIWant.Select(c => new
                        {
                            c.CardId,
                            c.CardInfoId,
                            c.Name,
                            c.SetName,
                            c.ImageSmall,
                            c.Condition,
                            c.Language,
                            c.Finish,
                            c.Quantity,
                            c.PriceEur,
                            c.AskingPrice,
                            c.WishlistPriority
                        }),
                        iHaveTheyWant = m.IHaveTheyWant.Select(c => new
                        {
                            c.CardId,
                            c.CardInfoId,
                            c.Name,
                            c.SetName,
                            c.ImageSmall,
                            c.Condition,
                            c.Language,
                            c.Finish,
                            c.Quantity,
                            c.PriceEur,
                            c.AskingPrice,
                            c.WishlistPriority
                        })
                    })
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Errore durante il matchmaking");
                return StatusCode(500, new { message = "Errore interno del server" });
            }
        }

        private int GetCurrentUserId()
        {
            var userIdClaim = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            return int.TryParse(userIdClaim, out var userId) ? userId : 0;
        }
    }
}
