using PaperTrade.Api.Dto;
using PaperTrade.Api.Models;

namespace PaperTrade.Api.Services
{
    /// <summary>The parts of a stored trade the history replay needs.</summary>
    public record HistoryTrade(int EtfId, TradeSide Side, decimal Quantity, decimal Price, decimal Fee, decimal Total, DateOnly PriceDate);

    /// <summary>Cash received from a dividend on its ex-date.</summary>
    public record HistoryDividend(DateOnly ExDate, decimal Total);

    /// <summary>
    /// Rebuilds a portfolio's weekly or daily value by replaying its trades from the starting cash. Pure: prices come in
    /// through a lookup, so it is unit-tested without a database.
    /// </summary>
    public static class PortfolioHistoryCalculator
    {
        /// <param name="trades">Trades in execution order.</param>
        /// <param name="weeks">Ascending price dates (weeks, or trading days) to produce a point for.</param>
        /// <param name="priceAt">Close of an ETF on exactly that date, or null; missing dates carry the last close forward.</param>
        /// <param name="dividends">Dividends received, by ex-date ascending.</param>
        public static IReadOnlyList<ValuePointDto> Build(
            decimal startingCash,
            IReadOnlyList<HistoryTrade> trades,
            IReadOnlyList<DateOnly> weeks,
            Func<int, DateOnly, decimal?> priceAt,
            IReadOnlyList<HistoryDividend>? dividends = null)
        {
            var cash = startingCash;
            var positions = new Dictionary<int, (decimal Quantity, decimal AverageCost)>();
            var lastPrice = new Dictionary<int, decimal>();
            var points = new List<ValuePointDto>(weeks.Count);
            var next = 0;
            var nextDividend = 0;

            foreach (var week in weeks)
            {
                for (; next < trades.Count && trades[next].PriceDate <= week; next++)
                {
                    cash = Apply(trades[next], cash, positions);
                    // Until a close is known, the ETF is worth what it last traded at
                    lastPrice[trades[next].EtfId] = trades[next].Price;
                }

                for (; nextDividend < dividends?.Count && dividends[nextDividend].ExDate <= week; nextDividend++)
                    cash += dividends[nextDividend].Total;

                decimal holdingsValue = 0m, invested = 0m;
                foreach (var (etfId, position) in positions)
                {
                    if (priceAt(etfId, week) is decimal close)
                        lastPrice[etfId] = close;
                    var price = lastPrice.TryGetValue(etfId, out var known) ? known : position.AverageCost;
                    holdingsValue += TradeCalculator.Money(position.Quantity * price);
                    invested += TradeCalculator.Money(position.Quantity * position.AverageCost);
                }
                points.Add(new ValuePointDto(week, cash + holdingsValue, cash, invested));
            }
            return points;
        }

        /// <summary>Same cash and average-cost rules as <see cref="TradeCalculator"/>.</summary>
        private static decimal Apply(HistoryTrade trade, decimal cash, Dictionary<int, (decimal Quantity, decimal AverageCost)> positions)
        {
            positions.TryGetValue(trade.EtfId, out var position);
            if (trade.Side == TradeSide.Buy)
            {
                var quantity = position.Quantity + trade.Quantity;
                var averageCost = TradeCalculator.RoundPrice(
                    (position.Quantity * position.AverageCost + trade.Quantity * trade.Price + trade.Fee) / quantity);
                positions[trade.EtfId] = (quantity, averageCost);
                return cash - trade.Total;
            }

            var remaining = position.Quantity - trade.Quantity;
            if (remaining <= 0)
                positions.Remove(trade.EtfId);
            else
                positions[trade.EtfId] = (remaining, position.AverageCost);
            return cash + trade.Total;
        }
    }
}
