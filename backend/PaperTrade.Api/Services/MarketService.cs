using Microsoft.EntityFrameworkCore;
using PaperTrade.Api.Data;
using PaperTrade.Api.Dto;

namespace PaperTrade.Api.Services
{
    public interface IMarketService
    {
        /// <summary>All ETFs with a price on or before <paramref name="asOf"/> (default: latest data), by symbol.</summary>
        Task<IReadOnlyList<EtfSummaryDto>> GetEtfsAsync(DateOnly? asOf = null, CancellationToken ct = default);

        /// <summary>Null when the symbol is unknown or has no price on or before <paramref name="asOf"/>.</summary>
        Task<EtfDetailDto?> GetEtfAsync(string symbol, DateOnly? asOf = null, CancellationToken ct = default);

        /// <summary>Daily closes of the last year, ascending; empty when there are none yet. Null when the symbol is unknown.</summary>
        Task<IReadOnlyList<PricePointDto>?> GetDailyPricesAsync(string symbol, CancellationToken ct = default);

        /// <summary>
        /// Weekly prices between <paramref name="from"/> and <paramref name="to"/> (inclusive). <paramref name="to"/>
        /// defaults to the latest week, <paramref name="from"/> to 5 years before it. Null when the symbol is unknown.
        /// </summary>
        Task<IReadOnlyList<PricePointDto>?> GetPricesAsync(string symbol, DateOnly? from, DateOnly? to, CancellationToken ct = default);
    }

    public class MarketService : IMarketService
    {
        public const int DefaultHistoryYears = 5;
        // Enough for a 1-week change even around holidays
        private const int RecentDays = 21;

        private readonly PaperTradeDbContext _db;

        public MarketService(PaperTradeDbContext db) => _db = db;

        public async Task<IReadOnlyList<EtfSummaryDto>> GetEtfsAsync(DateOnly? asOf = null, CancellationToken ct = default)
        {
            var prices = _db.EtfPrices.AsNoTracking();
            if (asOf is DateOnly limit)
                prices = prices.Where(p => p.Date <= limit);

            var latest = await prices.MaxAsync(p => (DateOnly?)p.Date, ct);
            if (latest is not DateOnly latestDate)
                return [];

            // 1W and 1Y changes need only a little over a year of history
            var cutoff = latestDate.AddYears(-1).AddDays(-14);
            var recent = await prices
                .Where(p => p.Date >= cutoff)
                .Select(p => new { p.EtfId, p.Date, p.Close })
                .ToListAsync(ct);
            var seriesByEtf = recent
                .GroupBy(p => p.EtfId)
                .ToDictionary(g => g.Key, g => g.OrderBy(p => p.Date).Select(p => new PricePointDto(p.Date, p.Close)).ToList());

            var etfs = await _db.Etfs.AsNoTracking().OrderBy(e => e.Symbol).ToListAsync(ct);
            // A simulation (asOf) lives on weekly prices only
            var days = asOf == null ? await RecentDaysAsync(null, ct) : [];
            return etfs
                .Where(e => seriesByEtf.ContainsKey(e.Id))
                .Select(e =>
                {
                    var summary = MarketCalculator.BuildSummary(e, seriesByEtf[e.Id]);
                    return days.TryGetValue(e.Id, out var d) && MarketCalculator.Daily(d, summary.LatestWeek) is var (latest, day, week)
                        ? summary with { LatestPrice = latest.Close, LatestDate = latest.Date, Change1D = day, Change1W = week ?? summary.Change1W }
                        : summary;
                })
                .ToList();
        }

        public async Task<EtfDetailDto?> GetEtfAsync(string symbol, DateOnly? asOf = null, CancellationToken ct = default)
        {
            var etf = await FindEtfAsync(symbol, ct);
            if (etf == null)
                return null;

            var prices = _db.EtfPrices.AsNoTracking().Where(p => p.EtfId == etf.Id);
            if (asOf is DateOnly limit)
                prices = prices.Where(p => p.Date <= limit);
            var series = await prices
                .OrderBy(p => p.Date)
                .Select(p => new PricePointDto(p.Date, p.Close))
                .ToListAsync(ct);

            if (series.Count == 0)
                return null;

            var detail = MarketCalculator.BuildDetail(etf, series);
            var days = asOf == null ? await RecentDaysAsync(etf.Id, ct) : [];
            return days.TryGetValue(etf.Id, out var d) && MarketCalculator.Daily(d, detail.LatestWeek) is var (latest, day, week)
                ? detail with { LatestPrice = latest.Close, LatestDate = latest.Date, Change1D = day, Change1W = week ?? detail.Change1W }
                : detail;
        }

        public async Task<IReadOnlyList<PricePointDto>?> GetDailyPricesAsync(string symbol, CancellationToken ct = default)
        {
            var etf = await FindEtfAsync(symbol, ct);
            if (etf == null)
                return null;

            var days = _db.EtfDailyPrices.AsNoTracking().Where(p => p.EtfId == etf.Id);
            if (await days.MaxAsync(p => (DateOnly?)p.Date, ct) is not DateOnly latest)
                return [];
            var from = latest.AddYears(-1);
            return await days
                .Where(p => p.Date >= from)
                .OrderBy(p => p.Date)
                .Select(p => new PricePointDto(p.Date, p.Close))
                .ToListAsync(ct);
        }

        /// <summary>The last days before the newest stored day, ascending, per ETF (or for one ETF).</summary>
        private async Task<Dictionary<int, List<PricePointDto>>> RecentDaysAsync(int? etfId, CancellationToken ct)
        {
            var days = _db.EtfDailyPrices.AsNoTracking();
            if (etfId is int id)
                days = days.Where(p => p.EtfId == id);
            if (await days.MaxAsync(p => (DateOnly?)p.Date, ct) is not DateOnly latest)
                return [];

            var from = latest.AddDays(-RecentDays);
            var rows = await days
                .Where(p => p.Date >= from)
                .Select(p => new { p.EtfId, p.Date, p.Close })
                .ToListAsync(ct);
            return rows
                .GroupBy(p => p.EtfId)
                .ToDictionary(g => g.Key, g => g.OrderBy(p => p.Date).Select(p => new PricePointDto(p.Date, p.Close)).ToList());
        }

        public async Task<IReadOnlyList<PricePointDto>?> GetPricesAsync(string symbol, DateOnly? from, DateOnly? to, CancellationToken ct = default)
        {
            var etf = await FindEtfAsync(symbol, ct);
            if (etf == null)
                return null;

            var prices = _db.EtfPrices.AsNoTracking().Where(p => p.EtfId == etf.Id);
            if (to is DateOnly toDate)
                prices = prices.Where(p => p.Date <= toDate);

            if (from is not DateOnly fromDate)
            {
                var latest = await prices.MaxAsync(p => (DateOnly?)p.Date, ct);
                if (latest is not DateOnly latestDate)
                    return [];
                fromDate = latestDate.AddYears(-DefaultHistoryYears);
            }

            return await prices
                .Where(p => p.Date >= fromDate)
                .OrderBy(p => p.Date)
                .Select(p => new PricePointDto(p.Date, p.Close))
                .ToListAsync(ct);
        }

        private Task<Models.Etf?> FindEtfAsync(string symbol, CancellationToken ct)
        {
            var normalized = symbol.Trim().ToUpperInvariant();
            return _db.Etfs.AsNoTracking().SingleOrDefaultAsync(e => e.Symbol == normalized, ct);
        }
    }
}
