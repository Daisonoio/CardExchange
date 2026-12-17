namespace CardExchange.API.Services.Stores
{
    /// <summary>
    /// Lavori frequenti dei negozi (sezione Jobs:StoreJobs): ogni minuto le richieste di unirsi a un tavolo rimaste senza
    /// risposta diventano accettate; ogni due minuti si controllano le carte arrivate per "Avvisami quando arriva".
    /// </summary>
    public class StoreBackgroundJobs : BackgroundService
    {
        private readonly IServiceScopeFactory _scopes;
        private readonly IConfiguration _configuration;
        private readonly ILogger<StoreBackgroundJobs> _logger;
        /// <summary>Ora (italiana) da cui partono i consigli del giorno; il giorno in cui sono già partiti.</summary>
        public const int TipsHour = 10, TipsUntilHour = 19;
        private DateOnly? _tipsDay;

        public StoreBackgroundJobs(IServiceScopeFactory scopes, IConfiguration configuration, ILogger<StoreBackgroundJobs> logger)
        {
            _scopes = scopes;
            _configuration = configuration;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            if (!_configuration.GetValue("Jobs:StoreJobs:Enabled", true)) return;
            var tick = 0;
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(15), stoppingToken);
                while (!stoppingToken.IsCancellationRequested)
                {
                    await RunAsync(includeRequests: tick % 2 == 0, stoppingToken);
                    tick++;
                    await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
            }
        }

        private async Task RunAsync(bool includeRequests, CancellationToken ct)
        {
            using var scope = _scopes.CreateScope();
            var now = DateTime.UtcNow;
            try
            {
                var accepted = await scope.ServiceProvider.GetRequiredService<PlayTableService>().FinalizeAutoAcceptedAsync(now, ct);
                if (accepted > 0) _logger.LogInformation("Tavoli: {Count} richieste accettate in automatico", accepted);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                _logger.LogError(ex, "Accettazione automatica delle richieste ai tavoli non riuscita");
            }
            // Consigli ai negozi: una volta al giorno, alle 10 (mai di notte)
            var local = TimeZoneInfo.ConvertTimeFromUtc(now, CardExchange.Core.Rules.TimeZones.Italy);
            var today = DateOnly.FromDateTime(local);
            if (local.Hour >= TipsHour && local.Hour < TipsUntilHour && _tipsDay != today)
            {
                _tipsDay = today;
                try
                {
                    var tips = await scope.ServiceProvider.GetRequiredService<StoreTips>().NotifyAsync(now, ct);
                    if (tips > 0) _logger.LogInformation("Consigli ai negozi: {Count} notifiche", tips);
                }
                catch (Exception ex) when (!ct.IsCancellationRequested)
                {
                    _logger.LogError(ex, "Consigli ai negozi non inviati");
                }
            }
            if (!includeRequests) return;
            try
            {
                var notified = await scope.ServiceProvider.GetRequiredService<StoreCardRequestService>().SweepAsync(now, ct);
                if (notified > 0) _logger.LogInformation("Avvisami quando arriva: {Count} notifiche inviate", notified);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                _logger.LogError(ex, "Controllo delle carte arrivate non riuscito");
            }
        }
    }
}
