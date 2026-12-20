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

        /// <summary>
        /// Weekly prices between <paramref name="from"/> and <paramref name="to"/> (inclusive). <paramref name="to"/>
        /// defaults to the latest week, <paramref name="from"/> to 5 years before it. Null when the symbol is unknown.
        /// </summary>
        Task<IReadOnlyList<PricePointDto>?> GetPricesAsync(string symbol, DateOnly? from, DateOnly? to, CancellationToken ct = default);
    }

    public class MarketService : IMarketService
    {
        public const int DefaultHistoryYears = 5;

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
            return etfs
                .Where(e => seriesByEtf.ContainsKey(e.Id))
                .Select(e => MarketCalculator.BuildSummary(e, seriesByEtf[e.Id]))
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

            return series.Count == 0 ? null : MarketCalculator.BuildDetail(etf, series);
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
