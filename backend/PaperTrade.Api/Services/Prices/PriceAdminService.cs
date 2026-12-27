using Microsoft.EntityFrameworkCore;
using PaperTrade.Api.Data;
using PaperTrade.Api.Dto;
using PaperTrade.Api.Models;

namespace PaperTrade.Api.Services.Prices
{
    public interface IPriceAdminService
    {
        Task<IReadOnlyList<PriceStatusDto>> GetStatusAsync(CancellationToken ct = default);

        /// <summary>
        /// Downloads and stores new days and weeks. With <paramref name="onlyDueWeeks"/> the long weekly history is
        /// only requested when a new complete week can exist.
        /// </summary>
        Task<PriceRefreshResultDto> RefreshAsync(bool onlyDueWeeks = false, CancellationToken ct = default);
    }

    /// <summary>Price status per ETF, and the price update used by the admin page and by <see cref="PriceUpdater"/>.</summary>
    public class PriceAdminService : IPriceAdminService
    {
        private const int DailyLookBackDays = 14;
        private static readonly SemaphoreSlim RefreshLock = new(1, 1);

        private readonly PaperTradeDbContext _db;
        private readonly IPriceDownloader _downloader;
        private readonly IDividendService _dividends;
        private readonly ILogger<PriceAdminService> _logger;
        private readonly TimeProvider _time;
        private readonly TimeSpan _delayBetweenSymbols;

        public PriceAdminService(
            PaperTradeDbContext db,
            IPriceDownloader downloader,
            IDividendService dividends,
            ILogger<PriceAdminService> logger,
            TimeProvider time,
            IConfiguration configuration)
        {
            _db = db;
            _downloader = downloader;
            _dividends = dividends;
            _logger = logger;
            _time = time;
            // Pause between symbols to be polite to Yahoo (0 in tests)
            _delayBetweenSymbols = TimeSpan.FromSeconds(configuration.GetValue("PriceRefresh:DelaySeconds", 1.0));
        }

        public async Task<IReadOnlyList<PriceStatusDto>> GetStatusAsync(CancellationToken ct = default)
        {
            var stats = await _db.EtfPrices
                .GroupBy(p => p.EtfId)
                .Select(g => new { EtfId = g.Key, First = g.Min(p => p.Date), Latest = g.Max(p => p.Date), Count = g.Count() })
                .ToDictionaryAsync(s => s.EtfId, ct);
            var latestDays = await LatestDaysAsync(ct);
            var etfs = await _db.Etfs.AsNoTracking().OrderBy(e => e.Symbol).ToListAsync(ct);

            return etfs.Select(e =>
                {
                    DateOnly? latestDay = latestDays.TryGetValue(e.Id, out var d) ? d : null;
                    return stats.TryGetValue(e.Id, out var s)
                        ? new PriceStatusDto(e.Symbol, e.Name, s.First, s.Latest, s.Count, latestDay)
                        : new PriceStatusDto(e.Symbol, e.Name, null, null, 0, latestDay);
                })
                .ToList();
        }

        public async Task<PriceRefreshResultDto> RefreshAsync(bool onlyDueWeeks = false, CancellationToken ct = default)
        {
            // The automatic update and the admin button must not insert the same rows at the same time
            await RefreshLock.WaitAsync(ct);
            try
            {
                return await RefreshAllAsync(onlyDueWeeks, ct);
            }
            finally
            {
                RefreshLock.Release();
            }
        }

        private async Task<PriceRefreshResultDto> RefreshAllAsync(bool onlyDueWeeks, CancellationToken ct)
        {
            var today = DateOnly.FromDateTime(_time.GetUtcNow().UtcDateTime);
            var etfs = await _db.Etfs.AsNoTracking().OrderBy(e => e.Symbol).ToListAsync(ct);
            var latestWeeks = await _db.EtfPrices
                .GroupBy(p => p.EtfId)
                .Select(g => new { EtfId = g.Key, Latest = g.Max(p => p.Date) })
                .ToDictionaryAsync(x => x.EtfId, x => x.Latest, ct);
            var latestDays = await LatestDaysAsync(ct);

            var items = new List<PriceRefreshItemDto>();
            for (var i = 0; i < etfs.Count; i++)
            {
                var etf = etfs[i];
                if (i > 0 && _delayBetweenSymbols > TimeSpan.Zero)
                    await Task.Delay(_delayBetweenSymbols, _time, ct);

                DateOnly? latestWeek = latestWeeks.TryGetValue(etf.Id, out var w) ? w : null;
                DateOnly? latestDay = latestDays.TryGetValue(etf.Id, out var d) ? d : null;
                try
                {
                    items.Add(await RefreshEtfAsync(etf, latestWeek, latestDay, today, onlyDueWeeks, ct));
                }
                catch (DbUpdateException ex)
                {
                    // e.g. another instance of the app stored the same rows first: the next update sorts it out
                    _logger.LogWarning(ex, "Could not store new prices of {Symbol}.", etf.Symbol);
                    items.Add(new PriceRefreshItemDto(etf.Symbol, 0, 0, latestWeek, latestDay, "Could not be stored."));
                }
                finally
                {
                    _db.ChangeTracker.Clear();
                }
            }

            var weeks = items.Sum(i => i.AddedWeeks);
            var days = items.Sum(i => i.AddedDays);
            var failed = items.Where(i => i.Error != null).Select(i => i.Symbol).ToList();
            _logger.LogInformation("Price refresh added {Days} days and {Weeks} weeks.", days, weeks);
            if (failed.Count > 0)
                _logger.LogWarning("Price refresh failed for {Count} ETFs: {Symbols}.", failed.Count, string.Join(", ", failed));
            await _dividends.PayAsync(ct);
            return new PriceRefreshResultDto(weeks, days, items);
        }

        private async Task<PriceRefreshItemDto> RefreshEtfAsync(
            Etf etf, DateOnly? latestWeek, DateOnly? latestDay, DateOnly today, bool onlyDueWeeks, CancellationToken ct)
        {
            // Weeks are stored by their Monday, so the next one is complete 14 days after the latest stored one
            IReadOnlyList<PricePointDto>? weeks = [];
            if (!onlyDueWeeks || latestWeek == null || latestWeek.Value.AddDays(14) <= today)
                weeks = await _downloader.DownloadAsync(etf.Symbol, today, ct);
            var adjusted = true;
            if (weeks is { Count: > 0 } && latestWeek != null)
            {
                // Saved together with the new weeks below, so old and new ones always fit together
                var storedWeeks = await _db.EtfPrices.Where(p => p.EtfId == etf.Id).ToListAsync(ct);
                adjusted = WeeklyPriceAdjuster.TryAdjust(storedWeeks, weeks);
                if (!adjusted)
                    _logger.LogWarning("Stored weeks of {Symbol} do not match the download and were left as they are.", etf.Symbol);
            }
            var newWeeks = (weeks ?? []).Where(r => latestWeek == null || r.Date > latestWeek).ToList();
            _db.EtfPrices.AddRange(newWeeks.Select(r => new EtfPrice { EtfId = etf.Id, Date = r.Date, Close = r.Close }));

            // Look back a little: Yahoo sometimes publishes a day's price only days later. Stored days are kept as is.
            var from = latestDay?.AddDays(-DailyLookBackDays) ?? today.AddYears(-1);
            var daily = await _downloader.DownloadDailyAsync(etf.Symbol, from, ct);
            var storedDays = await _db.EtfDailyPrices
                .Where(p => p.EtfId == etf.Id && p.Date >= from)
                .Select(p => p.Date)
                .ToHashSetAsync(ct);
            var newDays = (daily?.Days ?? []).Where(r => r.Date >= from && !storedDays.Contains(r.Date)).ToList();
            _db.EtfDailyPrices.AddRange(newDays.Select(r => new EtfDailyPrice { EtfId = etf.Id, Date = r.Date, Close = r.Close }));

            var storedDividends = await _db.EtfDividends
                .Where(d => d.EtfId == etf.Id && d.ExDate >= from)
                .Select(d => d.ExDate)
                .ToHashSetAsync(ct);
            _db.EtfDividends.AddRange((daily?.Dividends ?? [])
                .Where(d => d.ExDate >= from && !storedDividends.Contains(d.ExDate))
                .Select(d => new EtfDividend { EtfId = etf.Id, ExDate = d.ExDate, AmountPerShare = d.AmountPerShare }));

            await _db.SaveChangesAsync(ct);

            if (newDays.Count > 0 && (latestDay == null || newDays[^1].Date > latestDay))
                latestDay = newDays[^1].Date;
            return new PriceRefreshItemDto(etf.Symbol, newWeeks.Count, newDays.Count,
                newWeeks.Count > 0 ? newWeeks[^1].Date : latestWeek, latestDay,
                weeks == null || daily == null ? "Download failed." : adjusted ? null : "Older weeks could not be adjusted for dividends.");
        }

        private Task<Dictionary<int, DateOnly>> LatestDaysAsync(CancellationToken ct) =>
            _db.EtfDailyPrices
                .GroupBy(p => p.EtfId)
                .Select(g => new { EtfId = g.Key, Latest = g.Max(p => p.Date) })
                .ToDictionaryAsync(x => x.EtfId, x => x.Latest, ct);
    }
}
