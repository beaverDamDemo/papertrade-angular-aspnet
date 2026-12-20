using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using PaperTrade.Api.Data;
using PaperTrade.Api.Dto;
using PaperTrade.Api.Models;
using PaperTrade.Api.Options;

namespace PaperTrade.Api.Services
{
    /// <summary>
    /// Valuation, trading, trade history and reset for any portfolio, live or time machine. Callers resolve and
    /// authorize the portfolio first. A null date means "at the latest price"; a time machine passes its current date.
    /// </summary>
    public interface ITradingService
    {
        /// <summary>The portfolio valued at <paramref name="asOf"/>, or null when it does not exist.</summary>
        Task<PortfolioDto?> GetPortfolioAsync(int portfolioId, DateOnly? asOf = null, CancellationToken ct = default);

        /// <summary>
        /// Executes an order at the latest price of the ETF, or, with <paramref name="exactDate"/>, at its price of
        /// exactly that week (rejected when the ETF has none).
        /// </summary>
        Task<ServiceResult<TradeResultDto>> ExecuteTradeAsync(int portfolioId, TradeRequestDto request, DateOnly? exactDate = null, CancellationToken ct = default);

        /// <summary>Trades newest first, optionally for one symbol.</summary>
        Task<PagedResult<TradeDto>> GetTradesAsync(int portfolioId, int page, int pageSize, string? symbol = null, CancellationToken ct = default);

        /// <summary>
        /// Weekly value series from the portfolio's start date (or first trade week) to <paramref name="asOf"/>
        /// (default: the latest price week). Null when the portfolio does not exist.
        /// </summary>
        Task<IReadOnlyList<ValuePointDto>?> GetHistoryAsync(int portfolioId, DateOnly? asOf = null, CancellationToken ct = default);

        /// <summary>Deletes holdings and trades and restores the starting cash.</summary>
        Task<PortfolioDto?> ResetAsync(int portfolioId, CancellationToken ct = default);
    }

    public class TradingService : ITradingService
    {
        private const int ReturnDecimals = 6;

        private readonly PaperTradeDbContext _db;
        private readonly TradingSettings _settings;

        public TradingService(PaperTradeDbContext db, IOptions<TradingSettings> settings)
        {
            _db = db;
            _settings = settings.Value;
        }

        public async Task<PortfolioDto?> GetPortfolioAsync(int portfolioId, DateOnly? asOf = null, CancellationToken ct = default)
        {
            var portfolio = await _db.Portfolios.AsNoTracking()
                .Include(p => p.Holdings).ThenInclude(h => h.Etf)
                .SingleOrDefaultAsync(p => p.Id == portfolioId, ct);
            if (portfolio == null)
                return null;

            var valuationDate = asOf ?? await LatestPriceDateAsync(ct);
            var prices = valuationDate is DateOnly d
                ? await LatestPricesAsync(portfolio.Holdings.Select(h => h.EtfId), d, ct)
                : new Dictionary<int, decimal>();
            var realized = await _db.Trades
                .Where(t => t.PortfolioId == portfolioId && t.RealizedPnl != null)
                .SumAsync(t => t.RealizedPnl, ct) ?? 0m;

            var rows = portfolio.Holdings
                .Select(h =>
                {
                    // A held ETF always has a price by the valuation date; fall back to cost just in case
                    var price = prices.TryGetValue(h.EtfId, out var p) ? p : h.AverageCost;
                    return (Holding: h, Price: price, Value: TradeCalculator.Money(h.Quantity * price));
                })
                .ToList();
            var holdingsValue = rows.Sum(r => r.Value);
            var totalValue = portfolio.Cash + holdingsValue;

            var holdings = rows
                .OrderByDescending(r => r.Value)
                .ThenBy(r => r.Holding.Etf!.Symbol)
                .Select(r => new HoldingDto(
                    r.Holding.Etf!.Symbol,
                    r.Holding.Etf.Name,
                    r.Holding.Quantity,
                    r.Holding.AverageCost,
                    r.Price,
                    r.Value,
                    TradeCalculator.Money((r.Price - r.Holding.AverageCost) * r.Holding.Quantity),
                    r.Holding.AverageCost > 0 ? Fraction(r.Price / r.Holding.AverageCost - 1) : 0m,
                    totalValue > 0 ? Fraction(r.Value / totalValue) : 0m))
                .ToList();

            return new PortfolioDto(
                portfolio.Id,
                portfolio.Kind,
                portfolio.Name,
                portfolio.Cash,
                portfolio.StartingCash,
                holdingsValue,
                totalValue,
                portfolio.StartingCash > 0 ? Fraction((totalValue - portfolio.StartingCash) / portfolio.StartingCash) : 0m,
                holdings.Sum(h => h.UnrealizedPnl),
                realized,
                valuationDate,
                _settings.TradeFee,
                holdings);
        }

        public async Task<ServiceResult<TradeResultDto>> ExecuteTradeAsync(int portfolioId, TradeRequestDto request, DateOnly? exactDate = null, CancellationToken ct = default)
        {
            var symbol = request.Symbol.Trim().ToUpperInvariant();
            var etf = await _db.Etfs.AsNoTracking().SingleOrDefaultAsync(e => e.Symbol == symbol, ct);
            if (etf == null)
                return ServiceError.Validation(nameof(TradeRequestDto.Symbol), $"Unknown ETF '{symbol}'.");

            var prices = _db.EtfPrices.AsNoTracking().Where(p => p.EtfId == etf.Id);
            var price = exactDate is DateOnly week
                ? await prices.SingleOrDefaultAsync(p => p.Date == week, ct)
                : await prices.OrderByDescending(p => p.Date).FirstOrDefaultAsync(ct);
            if (price == null)
                return ServiceError.Validation(nameof(TradeRequestDto.Symbol),
                    exactDate is DateOnly w ? $"{symbol} has no price for the week of {w:yyyy-MM-dd}." : $"{symbol} has no prices.");

            // In-memory has no transactions; on PostgreSQL the read-modify-write runs in one
            await using var transaction = _db.Database.IsRelational() ? await _db.Database.BeginTransactionAsync(ct) : null;

            var portfolio = await _db.Portfolios
                .Include(p => p.Holdings)
                .SingleOrDefaultAsync(p => p.Id == portfolioId, ct);
            if (portfolio == null)
                return ServiceError.NotFound("Portfolio not found.");
            // A simulation that advanced since the caller read its date must not trade at the old week's price
            if (exactDate.HasValue && portfolio.Kind == PortfolioKind.TimeMachine && portfolio.CurrentDate != exactDate)
                return ServiceError.Conflict("The simulation moved to another week, please retry.");

            var holding = portfolio.Holdings.SingleOrDefault(h => h.EtfId == etf.Id);
            var calculation = TradeCalculator.Calculate(
                new TradeOrder(request.Side!.Value, request.Quantity, request.Amount),
                price.Close,
                _settings.TradeFee,
                new Position(portfolio.Cash, holding?.Quantity ?? 0m, holding?.AverageCost ?? 0m));
            if (calculation.Error is TradeError error)
                return ServiceError.Validation(error.Field, error.Message);

            var execution = calculation.Execution!;
            portfolio.Cash = execution.CashAfter;
            portfolio.Version = Guid.NewGuid();
            if (execution.QuantityAfter == 0)
            {
                if (holding != null)
                    _db.Holdings.Remove(holding);
            }
            else if (holding == null)
            {
                portfolio.Holdings.Add(new Holding { EtfId = etf.Id, Quantity = execution.QuantityAfter, AverageCost = execution.AverageCostAfter });
            }
            else
            {
                holding.Quantity = execution.QuantityAfter;
                holding.AverageCost = execution.AverageCostAfter;
            }

            var trade = new Trade
            {
                PortfolioId = portfolio.Id,
                EtfId = etf.Id,
                Side = execution.Side,
                Quantity = execution.Quantity,
                Price = execution.Price,
                Fee = execution.Fee,
                Total = execution.Total,
                RealizedPnl = execution.RealizedPnl,
                PriceDate = price.Date,
                ExecutedAt = DateTime.UtcNow
            };
            _db.Trades.Add(trade);

            try
            {
                await _db.SaveChangesAsync(ct);
                if (transaction != null)
                    await transaction.CommitAsync(ct);
            }
            catch (DbUpdateConcurrencyException)
            {
                return ServiceError.Conflict("Portfolio changed, please retry.");
            }
            finally
            {
                _db.ChangeTracker.Clear();
            }

            var updated = await GetPortfolioAsync(portfolioId, exactDate, ct);
            return new TradeResultDto(ToDto(trade, etf), updated!);
        }

        public async Task<PagedResult<TradeDto>> GetTradesAsync(int portfolioId, int page, int pageSize, string? symbol = null, CancellationToken ct = default)
        {
            var trades = _db.Trades.AsNoTracking().Where(t => t.PortfolioId == portfolioId);
            if (!string.IsNullOrWhiteSpace(symbol))
            {
                var normalized = symbol.Trim().ToUpperInvariant();
                trades = trades.Where(t => t.Etf!.Symbol == normalized);
            }

            var total = await trades.CountAsync(ct);
            var items = await trades
                .OrderByDescending(t => t.ExecutedAt).ThenByDescending(t => t.Id)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(t => new TradeDto(t.Id, t.Etf!.Symbol, t.Etf.Name, t.Side, t.Quantity, t.Price, t.Fee, t.Total,
                    t.RealizedPnl, t.PriceDate, t.ExecutedAt))
                .ToListAsync(ct);
            return new PagedResult<TradeDto>(items, page, pageSize, total);
        }

        public async Task<IReadOnlyList<ValuePointDto>?> GetHistoryAsync(int portfolioId, DateOnly? asOf = null, CancellationToken ct = default)
        {
            var portfolio = await _db.Portfolios.AsNoTracking().SingleOrDefaultAsync(p => p.Id == portfolioId, ct);
            if (portfolio == null)
                return null;
            if ((asOf ?? await LatestPriceDateAsync(ct)) is not DateOnly end)
                return [];

            var trades = await _db.Trades.AsNoTracking()
                .Where(t => t.PortfolioId == portfolioId && t.PriceDate <= end)
                .OrderBy(t => t.PriceDate).ThenBy(t => t.ExecutedAt).ThenBy(t => t.Id)
                .Select(t => new HistoryTrade(t.EtfId, t.Side, t.Quantity, t.Price, t.Fee, t.Total, t.PriceDate))
                .ToListAsync(ct);

            var start = portfolio.StartDate ?? (trades.Count > 0 ? trades[0].PriceDate : end);
            if (start > end)
                start = end;
            var weeks = await _db.EtfPrices.AsNoTracking()
                .Where(p => p.Date >= start && p.Date <= end)
                .Select(p => p.Date)
                .Distinct()
                .OrderBy(d => d)
                .ToListAsync(ct);

            var etfIds = trades.Select(t => t.EtfId).Distinct().ToList();
            var prices = (await _db.EtfPrices.AsNoTracking()
                    .Where(p => etfIds.Contains(p.EtfId) && p.Date >= start && p.Date <= end)
                    .Select(p => new { p.EtfId, p.Date, p.Close })
                    .ToListAsync(ct))
                .ToDictionary(p => (p.EtfId, p.Date), p => p.Close);

            return PortfolioHistoryCalculator.Build(portfolio.StartingCash, trades, weeks,
                (etfId, week) => prices.TryGetValue((etfId, week), out var close) ? close : null);
        }

        public async Task<PortfolioDto?> ResetAsync(int portfolioId, CancellationToken ct = default)
        {
            var portfolio = await _db.Portfolios
                .Include(p => p.Holdings)
                .Include(p => p.Trades)
                .SingleOrDefaultAsync(p => p.Id == portfolioId, ct);
            if (portfolio == null)
                return null;

            _db.Holdings.RemoveRange(portfolio.Holdings);
            _db.Trades.RemoveRange(portfolio.Trades);
            portfolio.Cash = portfolio.StartingCash;
            portfolio.Version = Guid.NewGuid();
            await _db.SaveChangesAsync(ct);
            _db.ChangeTracker.Clear();

            return await GetPortfolioAsync(portfolioId, portfolio.CurrentDate, ct);
        }

        private Task<DateOnly?> LatestPriceDateAsync(CancellationToken ct) =>
            _db.EtfPrices.MaxAsync(p => (DateOnly?)p.Date, ct);

        /// <summary>Close of the latest week on or before <paramref name="date"/> for each ETF.</summary>
        private async Task<Dictionary<int, decimal>> LatestPricesAsync(IEnumerable<int> etfIds, DateOnly date, CancellationToken ct)
        {
            var ids = etfIds.Distinct().ToList();
            if (ids.Count == 0)
                return new Dictionary<int, decimal>();

            // Weekly data has no long gaps; a year of look-back is plenty and keeps the query small
            var from = date.AddYears(-1);
            var rows = await _db.EtfPrices.AsNoTracking()
                .Where(p => ids.Contains(p.EtfId) && p.Date <= date && p.Date >= from)
                .Select(p => new { p.EtfId, p.Date, p.Close })
                .ToListAsync(ct);
            return rows
                .GroupBy(r => r.EtfId)
                .ToDictionary(g => g.Key, g => g.MaxBy(r => r.Date)!.Close);
        }

        private static TradeDto ToDto(Trade t, Etf etf) =>
            new(t.Id, etf.Symbol, etf.Name, t.Side, t.Quantity, t.Price, t.Fee, t.Total, t.RealizedPnl, t.PriceDate, t.ExecutedAt);

        private static decimal Fraction(decimal value) => Math.Round(value, ReturnDecimals, MidpointRounding.AwayFromZero);
    }
}
