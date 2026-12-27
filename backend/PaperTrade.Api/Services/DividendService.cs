using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using PaperTrade.Api.Data;
using PaperTrade.Api.Dto;
using PaperTrade.Api.Models;
using PaperTrade.Api.Options;

namespace PaperTrade.Api.Services
{
    public interface IDividendService
    {
        /// <summary>
        /// Credits dividends that live portfolios have earned and not received yet. Safe to run at any time and any
        /// number of times.
        /// </summary>
        Task PayAsync(CancellationToken ct = default);

        /// <summary>The latest dividends a portfolio received, newest first.</summary>
        Task<IReadOnlyList<DividendDto>> GetAsync(int portfolioId, CancellationToken ct = default);
    }

    /// <summary>
    /// Dividends of live portfolios. Shares held before the ex-date earn the dividend. Time machine portfolios get none:
    /// their weekly prices already include reinvested dividends.
    /// </summary>
    public class DividendService : IDividendService
    {
        private const int MaxListed = 100;
        // Older dividends were paid by an earlier run
        private const int LookBackDays = 60;

        private readonly PaperTradeDbContext _db;
        private readonly TradingSettings _settings;
        private readonly TimeProvider _time;
        private readonly ILogger<DividendService> _logger;

        public DividendService(PaperTradeDbContext db, IOptions<TradingSettings> settings, TimeProvider time, ILogger<DividendService> logger)
        {
            _db = db;
            _settings = settings.Value;
            _time = time;
            _logger = logger;
        }

        public async Task PayAsync(CancellationToken ct = default)
        {
            var from = DateOnly.FromDateTime(_time.GetUtcNow().UtcDateTime).AddDays(-LookBackDays);
            if (from < _settings.DividendsFrom)
                from = _settings.DividendsFrom;

            var recent = await _db.EtfDividends.AsNoTracking().Where(d => d.ExDate >= from).ToListAsync(ct);
            if (recent.Count == 0)
                return;
            var etfIds = recent.Select(d => d.EtfId).Distinct().ToList();
            var latestDays = await _db.EtfDailyPrices
                .Where(p => etfIds.Contains(p.EtfId))
                .GroupBy(p => p.EtfId)
                .Select(g => new { EtfId = g.Key, Latest = g.Max(p => p.Date) })
                .ToDictionaryAsync(x => x.EtfId, x => x.Latest, ct);
            // Wait for the close of the ex-date. Until then the price still includes the dividend, and people can still
            // trade at it, which changes who is entitled.
            var due = recent.Where(d => latestDays.TryGetValue(d.EtfId, out var latest) && latest >= d.ExDate).ToList();

            var trades = (await _db.Trades.AsNoTracking()
                    .Where(t => etfIds.Contains(t.EtfId) && t.Portfolio!.Kind == PortfolioKind.Live)
                    .Select(t => new { t.PortfolioId, t.EtfId, t.Side, t.Quantity, t.PriceDate })
                    .ToListAsync(ct))
                .ToLookup(t => t.EtfId);
            var paid = (await _db.PortfolioDividends.AsNoTracking()
                    .Where(d => d.ExDate >= from)
                    .Select(d => new { d.PortfolioId, d.EtfId, d.ExDate })
                    .ToListAsync(ct))
                .Select(d => (d.PortfolioId, d.EtfId, d.ExDate))
                .ToHashSet();

            var payments = due
                .SelectMany(d => trades[d.EtfId]
                    .Where(t => t.PriceDate < d.ExDate)
                    .GroupBy(t => t.PortfolioId)
                    .Select(g =>
                    {
                        var quantity = g.Sum(t => t.Side == TradeSide.Buy ? t.Quantity : -t.Quantity);
                        return new PortfolioDividend
                        {
                            PortfolioId = g.Key,
                            EtfId = d.EtfId,
                            ExDate = d.ExDate,
                            Quantity = quantity,
                            AmountPerShare = d.AmountPerShare,
                            Total = TradeCalculator.Money(quantity * d.AmountPerShare)
                        };
                    }))
                .Where(p => p.Total > 0 && !paid.Contains((p.PortfolioId, p.EtfId, p.ExDate)))
                .GroupBy(p => p.PortfolioId);

            foreach (var group in payments)
                await CreditAsync(group.Key, group.ToList(), ct);
        }

        private async Task CreditAsync(int portfolioId, List<PortfolioDividend> payments, CancellationToken ct)
        {
            try
            {
                var portfolio = await _db.Portfolios.SingleOrDefaultAsync(p => p.Id == portfolioId, ct);
                if (portfolio == null)
                    return;
                portfolio.Cash += payments.Sum(p => p.Total);
                portfolio.Version = Guid.NewGuid();
                _db.PortfolioDividends.AddRange(payments);
                await _db.SaveChangesAsync(ct); // cash and payments together, or neither
                _logger.LogInformation("Paid {Count} dividends to portfolio {PortfolioId}.", payments.Count, portfolioId);
            }
            catch (DbUpdateException ex)
            {
                // e.g. the user traded at this very moment: the next update pays it
                _logger.LogWarning(ex, "Could not pay dividends to portfolio {PortfolioId} yet.", portfolioId);
            }
            finally
            {
                _db.ChangeTracker.Clear();
            }
        }

        public async Task<IReadOnlyList<DividendDto>> GetAsync(int portfolioId, CancellationToken ct = default) =>
            await _db.PortfolioDividends.AsNoTracking()
                .Where(d => d.PortfolioId == portfolioId)
                .OrderByDescending(d => d.ExDate).ThenBy(d => d.Etf!.Symbol)
                .Take(MaxListed)
                .Select(d => new DividendDto(d.Etf!.Symbol, d.Etf.Name, d.ExDate, d.Quantity, d.AmountPerShare, d.Total))
                .ToListAsync(ct);
    }
}
