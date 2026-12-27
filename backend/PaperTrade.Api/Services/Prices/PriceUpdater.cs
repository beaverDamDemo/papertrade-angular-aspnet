namespace PaperTrade.Api.Services.Prices
{
    /// <summary>
    /// Keeps prices up to date without anyone clicking: updates at startup and every PriceRefresh:IntervalHours.
    /// Off with PriceRefresh:Automatic = false. A failed update is logged and retried at the next interval, and the
    /// app keeps working with the prices it has.
    /// </summary>
    public class PriceUpdater : BackgroundService
    {
        private readonly IServiceScopeFactory _scopes;
        private readonly ILogger<PriceUpdater> _logger;
        private readonly TimeProvider _time;
        private readonly TimeSpan _interval;

        public PriceUpdater(IServiceScopeFactory scopes, ILogger<PriceUpdater> logger, TimeProvider time, IConfiguration configuration)
        {
            _scopes = scopes;
            _logger = logger;
            _time = time;
            _interval = TimeSpan.FromHours(Math.Max(1, configuration.GetValue("PriceRefresh:IntervalHours", 4)));
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            using var timer = new PeriodicTimer(_interval, _time);
            try
            {
                do
                {
                    await UpdateAsync(stoppingToken);
                }
                while (await timer.WaitForNextTickAsync(stoppingToken));
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                // The app is shutting down
            }
        }

        private async Task UpdateAsync(CancellationToken ct)
        {
            try
            {
                using var scope = _scopes.CreateScope();
                await scope.ServiceProvider.GetRequiredService<IPriceAdminService>().RefreshAsync(onlyDueWeeks: true, ct);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                _logger.LogError(ex, "Automatic price update failed.");
            }
        }
    }
}
