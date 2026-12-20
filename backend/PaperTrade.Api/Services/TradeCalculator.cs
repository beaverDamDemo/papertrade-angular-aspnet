using System.Globalization;
using PaperTrade.Api.Models;

namespace PaperTrade.Api.Services
{
    /// <summary>What the user asked for: exactly one of Quantity (shares) or Amount (USD).</summary>
    public record TradeOrder(TradeSide Side, decimal? Quantity, decimal? Amount);

    /// <summary>The portfolio's cash and its current position in the traded ETF.</summary>
    public record Position(decimal Cash, decimal HeldQuantity, decimal AverageCost);

    /// <summary>A rule violation, keyed by the request field it belongs to ("Quantity" or "Amount").</summary>
    public record TradeError(string Field, string Message);

    /// <summary>The executed trade and the position after it.</summary>
    public record TradeExecution(
        TradeSide Side,
        decimal Quantity,
        decimal Price,
        decimal Fee,
        decimal Total,
        decimal? RealizedPnl,
        decimal CashAfter,
        decimal QuantityAfter,
        decimal AverageCostAfter);

    public record TradeCalculation(TradeExecution? Execution, TradeError? Error)
    {
        public static TradeCalculation Fail(string field, string message) => new(null, new TradeError(field, message));
    }

    /// <summary>
    /// The trading rules of AGENT_SPEC.md section 9 as pure functions: no database, fully unit-tested.
    /// Cash and fees are rounded to cents (away from zero), quantities down to 6 decimals, average cost to 4.
    /// </summary>
    public static class TradeCalculator
    {
        public const string QuantityField = "Quantity";
        public const string AmountField = "Amount";

        /// <summary>Selling by amount may overshoot the holding by this much value (rounding of the shown value).</summary>
        private const decimal SellAllTolerance = 0.01m;

        public static decimal Money(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
        public static decimal RoundQuantity(decimal value) => Math.Round(value, 6, MidpointRounding.ToZero);
        public static decimal RoundPrice(decimal value) => Math.Round(value, 4, MidpointRounding.AwayFromZero);

        public static TradeCalculation Calculate(TradeOrder order, decimal price, decimal fee, Position position)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(price);
            fee = Money(fee);

            if (order.Quantity.HasValue && order.Amount.HasValue)
                return TradeCalculation.Fail(QuantityField, "Enter either a quantity or an amount, not both.");
            if (!order.Quantity.HasValue && !order.Amount.HasValue)
                return TradeCalculation.Fail(QuantityField, "Enter a quantity or an amount.");

            var field = order.Quantity.HasValue ? QuantityField : AmountField;
            var held = position.HeldQuantity;
            decimal quantity;

            if (order.Quantity is decimal requested)
            {
                if (requested <= 0)
                    return TradeCalculation.Fail(QuantityField, "Quantity must be greater than 0.");
                quantity = RoundQuantity(requested);
                if (quantity == 0)
                    return TradeCalculation.Fail(QuantityField, "Quantity must be at least 0.000001.");
            }
            else
            {
                var amount = Math.Round(order.Amount!.Value, 2, MidpointRounding.ToZero);
                if (amount < fee + 1)
                    return TradeCalculation.Fail(AmountField, $"Amount must be at least {Usd(fee + 1)}.");

                if (order.Side == TradeSide.Buy)
                {
                    // amount − fee is a whole number of cents, so the rounded cost of this quantity never exceeds it
                    quantity = RoundQuantity((amount - fee) / price);
                    if (quantity == 0)
                        return TradeCalculation.Fail(AmountField, "Amount is too small to buy any shares.");
                }
                else
                {
                    quantity = RoundQuantity((amount + fee) / price);
                    if (quantity > held && held > 0 && (quantity - held) * price <= SellAllTolerance)
                        quantity = held; // "sell everything" typed as the displayed value
                }
            }

            var gross = Money(quantity * price);

            if (order.Side == TradeSide.Buy)
            {
                var total = gross + fee;
                if (total > position.Cash)
                    return TradeCalculation.Fail(field, $"Insufficient cash: this order costs {Usd(total)} but you have {Usd(position.Cash)}.");

                var quantityAfter = held + quantity;
                var averageCostAfter = RoundPrice((held * position.AverageCost + quantity * price + fee) / quantityAfter);
                return new TradeCalculation(new TradeExecution(TradeSide.Buy, quantity, price, fee, total, null,
                    position.Cash - total, quantityAfter, averageCostAfter), null);
            }

            if (held <= 0)
                return TradeCalculation.Fail(field, "You do not hold any shares of this ETF.");
            if (quantity > held)
                return TradeCalculation.Fail(field, $"Insufficient shares: you hold {held.ToString("0.######", CultureInfo.InvariantCulture)}.");
            if (gross <= fee)
                return TradeCalculation.Fail(field, "Sale too small to cover the fee.");

            var proceeds = gross - fee;
            var realized = Money((price - position.AverageCost) * quantity - fee);
            var remaining = held - quantity;
            return new TradeCalculation(new TradeExecution(TradeSide.Sell, quantity, price, fee, proceeds, realized,
                position.Cash + proceeds, remaining, remaining == 0 ? 0 : position.AverageCost), null);
        }

        private static string Usd(decimal value) => "$" + value.ToString("#,0.00", CultureInfo.InvariantCulture);
    }
}
