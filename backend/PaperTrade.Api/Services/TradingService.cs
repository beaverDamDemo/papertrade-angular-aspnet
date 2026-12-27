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
    /// authorize the portfolio first. A null date means live: the latest daily close, or the latest weekly one for an ETF
    /// without daily prices. A time machine passes its current date and only ever sees weekly prices.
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
        /// Value series from the portfolio's start date (or first trade) to <paramref name="asOf"/>: weekly for a time
        /// machine; daily up to the latest close when live (null). Null when the portfolio does not exist.
        /// </summary>
        Task<IReadOnlyList<ValuePointDto>?> GetHistoryAsync(int portfolioId, DateOnly? asOf = null, CancellationToken ct = default);

        /// <summary>Deletes holdings, trades and dividends and restores the starting cash.</summary>
        Task<PortfolioDto?> ResetAsync(int portfolioId, CancellationToken ct = default);
    }

    public class TradingService : ITradingService
    {
        private const int ReturnDecimals = 6;
        private const int DailyLookBackDays = 60;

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
                ? await LatestPricesAsync(portfolio.Holdings.Select(h => h.EtfId), d, live: asOf == null, ct)
                : new Dictionary<int, decimal>();
            var realized = await _db.Trades
                .Where(t => t.PortfolioId == portfolioId && t.RealizedPnl != null)
                .SumAsync(t => t.RealizedPnl, ct) ?? 0m;

            var dividends = await _db.PortfolioDividends
                .Where(d => d.PortfolioId == portfolioId)
                .SumAsync(d => d.Total, ct);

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
                dividends,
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
            // Live trades use the latest daily close, unless daily updates have fallen behind the weekly ones
            if (exactDate == null)
            {
                var day = await _db.EtfDailyPrices.AsNoTracking()
                    .Where(p => p.EtfId == etf.Id)
                    .OrderByDescending(p => p.Date)
                    .FirstOrDefaultAsync(ct);
                if (day != null && (price == null || day.Date >= price.Date))
                    price = new EtfPrice { EtfId = etf.Id, Date = day.Date, Close = day.Close };
            }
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

            if (asOf == null && trades.Count == 0)
                return [new ValuePointDto(end, portfolio.StartingCash, portfolio.StartingCash, 0m)];
            var dividends = await _db.PortfolioDividends.AsNoTracking()
                .Where(d => d.PortfolioId == portfolioId)
                .OrderBy(d => d.ExDate)
                .Select(d => new HistoryDividend(d.ExDate, d.Total))
                .ToListAsync(ct);
            if (asOf == null && await BuildDailyHistoryAsync(portfolio.StartingCash, trades, dividends, end, ct) is { } daily)
                return daily;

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
                (etfId, week) => prices.TryGetValue((etfId, week), out var close) ? close : null, dividends);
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
            _db.PortfolioDividends.RemoveRange(await _db.PortfolioDividends.Where(d => d.PortfolioId == portfolioId).ToListAsync(ct));
            portfolio.Cash = portfolio.StartingCash;
            portfolio.Version = Guid.NewGuid();
            await _db.SaveChangesAsync(ct);
            _db.ChangeTracker.Clear();

            return await GetPortfolioAsync(portfolioId, portfolio.CurrentDate, ct);
        }

        /// <summary>
        /// One point per trading day since the first trade, or null when the daily prices do not cover that period (the
        /// weekly history is used then).
        /// </summary>
        private async Task<IReadOnlyList<ValuePointDto>?> BuildDailyHistoryAsync(
            decimal startingCash, IReadOnlyList<HistoryTrade> trades, IReadOnlyList<HistoryDividend> dividends, DateOnly end, CancellationToken ct)
        {
            if (trades.Count == 0)
                return null;
            var first = trades[0].PriceDate;
            if (await _db.EtfDailyPrices.MinAsync(p => (DateOnly?)p.Date, ct) is not DateOnly firstDay || firstDay > first
                || await _db.EtfDailyPrices.MaxAsync(p => (DateOnly?)p.Date, ct) is not DateOnly lastDay || lastDay < first)
                return null;

            var etfIds = trades.Select(t => t.EtfId).Distinct().ToList();
            var weekly = (await _db.EtfPrices.AsNoTracking()
                    .Where(p => etfIds.Contains(p.EtfId) && p.Date >= first && p.Date <= end)
                    .Select(p => new { p.EtfId, p.Date, p.Close })
                    .ToListAsync(ct))
                .ToDictionary(p => (p.EtfId, p.Date), p => p.Close);
            var daily = (await _db.EtfDailyPrices.AsNoTracking()
                    .Where(p => etfIds.Contains(p.EtfId) && p.Date >= first && p.Date <= end)
                    .Select(p => new { p.EtfId, p.Date, p.Close })
                    .ToListAsync(ct))
                .ToDictionary(p => (p.EtfId, p.Date), p => p.Close);

            // Trades made before daily prices existed carry the Monday of a week but its closing (Friday) price:
            // replay them on that Friday, or the chart would show a gain or loss that never happened
            var dated = trades
                .Select(t => weekly.TryGetValue((t.EtfId, t.PriceDate), out var weekClose) && weekClose == t.Price
                             && !(daily.TryGetValue((t.EtfId, t.PriceDate), out var dayClose) && dayClose == t.Price)
                    ? t with { PriceDate = Min(t.PriceDate.AddDays(4), lastDay) } // that Friday may be a holiday
                    : t)
                .ToList();
            // Keep execution order: a later trade never happens before an earlier one
            for (var i = 1; i < dated.Count; i++)
                if (dated[i].PriceDate < dated[i - 1].PriceDate)
                    dated[i] = dated[i] with { PriceDate = dated[i - 1].PriceDate };

            var start = dated[0].PriceDate;
            var days = await _db.EtfDailyPrices.AsNoTracking()
                .Where(p => p.Date >= start && p.Date <= end)
                .Select(p => p.Date)
                .Distinct()
                .OrderBy(d => d)
                .ToListAsync(ct);
            // Every trade must be in the series, or its last point would not match the portfolio
            if (days.Count == 0 || days[^1] < dated[^1].PriceDate)
                return null;

            return PortfolioHistoryCalculator.Build(startingCash, dated, days,
                (etfId, day) => daily.TryGetValue((etfId, day), out var close) ? close
                    : weekly.TryGetValue((etfId, day), out var weekClose) ? weekClose : null, dividends);
        }

        private static DateOnly Min(DateOnly a, DateOnly b) => a < b ? a : b;

        /// <summary>The latest day with a price, daily or weekly.</summary>
        private async Task<DateOnly?> LatestPriceDateAsync(CancellationToken ct)
        {
            var week = await _db.EtfPrices.MaxAsync(p => (DateOnly?)p.Date, ct);
            var day = await _db.EtfDailyPrices.MaxAsync(p => (DateOnly?)p.Date, ct);
            return day == null || week > day ? week : day;
        }

        /// <summary>
        /// Close of the latest week on or before <paramref name="date"/> for each ETF; when <paramref name="live"/>,
        /// its latest daily close unless that is older.
        /// </summary>
        private async Task<Dictionary<int, decimal>> LatestPricesAsync(IEnumerable<int> etfIds, DateOnly date, bool live, CancellationToken ct)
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
            if (live)
            {
                // Concatenated last, so a daily close wins over a weekly one of the same date
                rows.AddRange(await _db.EtfDailyPrices.AsNoTracking()
                    .Where(p => ids.Contains(p.EtfId) && p.Date <= date && p.Date >= date.AddDays(-DailyLookBackDays))
                    .Select(p => new { p.EtfId, p.Date, p.Close })
                    .ToListAsync(ct));
            }
            return rows
                .GroupBy(r => r.EtfId)
                .ToDictionary(g => g.Key, g => g.OrderBy(r => r.Date).Last().Close);
        }

        private static TradeDto ToDto(Trade t, Etf etf) =>
            new(t.Id, etf.Symbol, etf.Name, t.Side, t.Quantity, t.Price, t.Fee, t.Total, t.RealizedPnl, t.PriceDate, t.ExecutedAt);

        private static decimal Fraction(decimal value) => Math.Round(value, ReturnDecimals, MidpointRounding.AwayFromZero);
    }
}
