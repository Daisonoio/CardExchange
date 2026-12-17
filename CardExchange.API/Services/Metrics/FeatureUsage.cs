using System.Security.Claims;
using System.Threading.Channels;
using CardExchange.Core.Entities;
using CardExchange.Infrastructure.Data;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;

namespace CardExchange.API.Services.Metrics
{
    /// <summary>
    /// Funzioni di cui si conta l'uso, con l'area a cui appartengono. "store" = strumenti del negozio (per queste si calcola anche
    /// quanti negozi verificati le usano). Una funzione nuova si aggiunge qui e con [TrackFeature] sull'azione che la usa.
    /// </summary>
    public static class FeatureCatalog
    {
        public const string Collector = "collector", Store = "store", Everyone = "everyone";

        public static readonly IReadOnlyDictionary<string, string> Areas = new Dictionary<string, string>
        {
            // Collezionisti (e chiunque usi l'app da collezionista)
            ["cards.add"] = Collector,
            ["cards.import"] = Collector,
            ["cards.scan"] = Collector,
            ["wishlist.add"] = Collector,
            ["explore.search"] = Collector,
            ["matchmaking.view"] = Collector,
            ["trade.propose"] = Collector,
            ["trade.accept"] = Collector,
            ["meetup.arrived"] = Collector,
            ["reservation.create"] = Collector,
            ["cardRequest.create"] = Collector,
            ["table.book"] = Collector,
            ["table.join"] = Collector,
            ["event.join"] = Collector,
            ["homeStore.set"] = Collector,
            ["chat.send"] = Everyone,
            ["live.create"] = Everyone,
            ["event.create"] = Everyone,
            // Negozi
            ["store.dashboard"] = Store,
            ["store.results"] = Store,
            ["store.demand"] = Store,
            ["store.reservation.confirm"] = Store,
            ["store.reservation.close"] = Store,
            ["store.offer.save"] = Store,
            ["store.offer.redeem"] = Store,
            ["store.buylist.add"] = Store,
            ["store.loyalty.stamp"] = Store,
            ["store.tables.save"] = Store,
            ["store.showcase.save"] = Store,
        };
    }

    /// <summary>Raccoglie gli usi senza rallentare le richieste: li scrive in blocco <see cref="FeatureUsageWriter"/>.</summary>
    public class FeatureUsageRecorder
    {
        public record Use(DateOnly Day, string Feature, int UserId);

        private readonly Channel<Use> _channel = Channel.CreateBounded<Use>(
            new BoundedChannelOptions(20_000) { FullMode = BoundedChannelFullMode.DropOldest, SingleReader = true });

        public ChannelReader<Use> Reader => _channel.Reader;

        public void Record(int userId, string feature, DateTime nowUtc)
        {
            if (userId <= 0 || !FeatureCatalog.Areas.ContainsKey(feature)) return;
            _channel.Writer.TryWrite(new Use(PlanMetrics.ItalianDay(nowUtc), feature, userId));
        }
    }

    public class FeatureUsageWriter : BackgroundService
    {
        public static readonly TimeSpan Retention = TimeSpan.FromDays(180);
        private readonly FeatureUsageRecorder _recorder;
        private readonly IServiceScopeFactory _scopes;
        private readonly ILogger<FeatureUsageWriter> _logger;
        private DateTime _lastCleanup = DateTime.MinValue;

        public FeatureUsageWriter(FeatureUsageRecorder recorder, IServiceScopeFactory scopes, ILogger<FeatureUsageWriter> logger)
        {
            _recorder = recorder;
            _scopes = scopes;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            var batch = new List<FeatureUsageRecorder.Use>();
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    if (!await _recorder.Reader.WaitToReadAsync(stoppingToken)) return;
                    await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
                    while (batch.Count < 2000 && _recorder.Reader.TryRead(out var u)) batch.Add(u);

                    using var scope = _scopes.CreateScope();
                    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                    await SaveAsync(db, batch, stoppingToken);

                    if (DateTime.UtcNow - _lastCleanup > TimeSpan.FromDays(1))
                    {
                        var limit = DateOnly.FromDateTime(DateTime.UtcNow - Retention);
                        await db.FeatureUsages.Where(f => f.Day < limit).ExecuteDeleteAsync(stoppingToken);
                        _lastCleanup = DateTime.UtcNow;
                    }
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    return;
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Conteggio dell'uso delle funzioni non salvato ({Count} usi)", batch.Count);
                }
                finally
                {
                    batch.Clear();
                }
            }
        }

        /// <summary>Somma gli usi alle righe del giorno (una per persona e funzione), creando quelle che mancano.</summary>
        public static async Task SaveAsync(ApplicationDbContext db, IReadOnlyList<FeatureUsageRecorder.Use> uses, CancellationToken ct = default)
        {
            foreach (var group in uses.GroupBy(u => u.Day))
            {
                var day = group.Key;
                var counts = group.GroupBy(u => (u.Feature, u.UserId)).ToDictionary(g => g.Key, g => g.Count());
                var users = counts.Keys.Select(k => k.UserId).Distinct().ToList();
                var existing = await db.FeatureUsages.Where(f => f.Day == day && users.Contains(f.UserId)).ToListAsync(ct);
                foreach (var ((feature, userId), n) in counts)
                {
                    var row = existing.FirstOrDefault(f => f.Feature == feature && f.UserId == userId);
                    if (row == null) db.FeatureUsages.Add(new FeatureUsage { Day = day, Feature = feature, UserId = userId, Count = n });
                    else row.Count += n;
                }
            }
            await db.SaveChangesAsync(ct);
        }
    }

    /// <summary>
    /// Conta l'uso di una funzione quando l'azione va a buon fine (risposta sotto 400), per l'utente che l'ha fatta.
    /// Esempio: [TrackFeature("store.showcase.save")].
    /// </summary>
    [AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
    public class TrackFeatureAttribute : Attribute, IAsyncActionFilter
    {
        public string Feature { get; }
        public TrackFeatureAttribute(string feature) => Feature = feature;

        public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            var executed = await next();
            if (executed.Exception != null && !executed.ExceptionHandled) return;
            var status = executed.HttpContext.Response.StatusCode;
            if (executed.Result is Microsoft.AspNetCore.Mvc.Infrastructure.IStatusCodeActionResult r && r.StatusCode is int s) status = s;
            if (status >= 400) return;
            var userId = int.TryParse(context.HttpContext.User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id) ? id : 0;
            context.HttpContext.RequestServices.GetService<FeatureUsageRecorder>()?.Record(userId, Feature, DateTime.UtcNow);
        }
    }

    public record FeatureUsageRow(string Feature, string Area, int Users, int Uses, int PreviousUsers, IReadOnlyDictionary<string, int> UsersByProfile,
        int? StoresUsing, int? VerifiedStores);

    /// <summary>Quali funzioni si usano davvero: persone e usi nel periodo, confronto col periodo prima, negozi che le usano.</summary>
    public class FeatureUsageReport
    {
        private readonly ApplicationDbContext _db;
        public FeatureUsageReport(ApplicationDbContext db) => _db = db;

        public async Task<List<FeatureUsageRow>> BuildAsync(DateTime nowUtc, int days = 30, CancellationToken ct = default)
        {
            var today = PlanMetrics.ItalianDay(nowUtc);
            var from = today.AddDays(-days + 1);
            var prevFrom = from.AddDays(-days);
            var rows = await _db.FeatureUsages.AsNoTracking().Where(f => f.Day >= prevFrom && f.Day <= today)
                .Select(f => new { f.Day, f.Feature, f.UserId, f.Count }).ToListAsync(ct);
            var userIds = rows.Select(r => r.UserId).Distinct().ToList();
            var profiles = await _db.Users.AsNoTracking().IgnoreQueryFilters().Where(u => userIds.Contains(u.Id))
                .Select(u => new { u.Id, u.ProfileType }).ToDictionaryAsync(u => u.Id, u => u.ProfileType, ct);
            var storeOwners = await _db.Stores.AsNoTracking().Where(s => s.Status == StoreStatus.Verified).Select(s => s.OwnerId).ToListAsync(ct);
            var ownerSet = storeOwners.ToHashSet();

            return FeatureCatalog.Areas.Select(kv =>
            {
                var current = rows.Where(r => r.Feature == kv.Key && r.Day >= from).ToList();
                var previous = rows.Where(r => r.Feature == kv.Key && r.Day < from).ToList();
                var people = current.Select(r => r.UserId).Distinct().ToList();
                var byProfile = people.GroupBy(u => profiles.TryGetValue(u, out var p) ? p.ToString() : "Unknown")
                    .ToDictionary(g => g.Key, g => g.Count());
                var isStore = kv.Value == FeatureCatalog.Store;
                return new FeatureUsageRow(kv.Key, kv.Value, people.Count, current.Sum(r => r.Count),
                    previous.Select(r => r.UserId).Distinct().Count(), byProfile,
                    isStore ? people.Count(ownerSet.Contains) : null, isStore ? ownerSet.Count : null);
            }).OrderBy(r => r.Area).ThenByDescending(r => r.Users).ToList();
        }
    }
}
