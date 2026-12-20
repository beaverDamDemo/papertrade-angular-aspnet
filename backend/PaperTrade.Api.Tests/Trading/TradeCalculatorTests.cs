using PaperTrade.Api.Models;
using PaperTrade.Api.Services;

namespace PaperTrade.Api.Tests.Trading;

/// <summary>Made-up prices and positions; every expected value is worked out in the comment next to it.</summary>
public class TradeCalculatorTests
{
    private const decimal Fee = 1m;
    private static readonly Position Empty = new(Cash: 10000m, HeldQuantity: 0m, AverageCost: 0m);

    private static TradeExecution Succeed(TradeOrder order, decimal price, Position position)
    {
        var result = TradeCalculator.Calculate(order, price, Fee, position);
        Assert.Null(result.Error);
        return result.Execution!;
    }

    private static TradeError Reject(TradeOrder order, decimal price, Position position)
    {
        var result = TradeCalculator.Calculate(order, price, Fee, position);
        Assert.Null(result.Execution);
        return result.Error!;
    }

    [Fact]
    public void Buy_by_quantity()
    {
        // 10 × 100 + 1 fee = 1001; average cost (1000 + 1) / 10 = 100.1
        var e = Succeed(new(TradeSide.Buy, 10m, null), 100m, Empty);

        Assert.Equal(10m, e.Quantity);
        Assert.Equal(1m, e.Fee);
        Assert.Equal(1001m, e.Total);
        Assert.Equal(8999m, e.CashAfter);
        Assert.Equal(10m, e.QuantityAfter);
        Assert.Equal(100.1m, e.AverageCostAfter);
        Assert.Null(e.RealizedPnl);
    }

    [Fact]
    public void Buy_by_amount_spends_at_most_the_amount()
    {
        // (1000 − 1) / 7 = 142.714285714… rounded down to 142.714285; cost 998.999995 → 999.00 + 1 fee = 1000
        var e = Succeed(new(TradeSide.Buy, null, 1000m), 7m, Empty);

        Assert.Equal(142.714285m, e.Quantity);
        Assert.Equal(1000m, e.Total);
        Assert.Equal(9000m, e.CashAfter);
    }

    [Fact]
    public void Buy_by_amount_equal_to_all_cash_is_allowed()
    {
        var e = Succeed(new(TradeSide.Buy, null, 10000m), 333.3333m, Empty);

        Assert.True(e.Total <= 10000m);
        Assert.True(e.CashAfter >= 0m);
    }

    [Fact]
    public void Average_cost_includes_fees_across_buys()
    {
        // (10 × 100.1 + 10 × 110 + 1) / 20 = 2102 / 20 = 105.1
        var position = new Position(8999m, 10m, 100.1m);
        var e = Succeed(new(TradeSide.Buy, 10m, null), 110m, position);

        Assert.Equal(20m, e.QuantityAfter);
        Assert.Equal(105.1m, e.AverageCostAfter);
        Assert.Equal(7898m, e.CashAfter); // 8999 − 1101
    }

    [Fact]
    public void Sell_partial()
    {
        // 4 × 120 = 480 − 1 fee = 479 proceeds; realized (120 − 100.1) × 4 − 1 = 78.6
        var position = new Position(8999m, 10m, 100.1m);
        var e = Succeed(new(TradeSide.Sell, 4m, null), 120m, position);

        Assert.Equal(479m, e.Total);
        Assert.Equal(78.6m, e.RealizedPnl);
        Assert.Equal(9478m, e.CashAfter);
        Assert.Equal(6m, e.QuantityAfter);
        Assert.Equal(100.1m, e.AverageCostAfter); // unchanged by a sell
    }

    [Fact]
    public void Sell_all()
    {
        var position = new Position(0m, 10m, 100.1m);
        var e = Succeed(new(TradeSide.Sell, 10m, null), 90m, position);

        Assert.Equal(0m, e.QuantityAfter);
        Assert.Equal(899m, e.Total); // 900 − 1
        Assert.Equal(-102m, e.RealizedPnl); // (90 − 100.1) × 10 − 1 = −101 − 1
    }

    [Fact]
    public void Sell_by_amount()
    {
        // (479 + 1) / 120 = 4 shares
        var position = new Position(0m, 10m, 100m);
        var e = Succeed(new(TradeSide.Sell, null, 479m), 120m, position);

        Assert.Equal(4m, e.Quantity);
        Assert.Equal(479m, e.Total);
    }

    [Fact]
    public void Sell_by_amount_a_cent_over_the_holding_sells_everything()
    {
        // (399.01 + 1) / 120 = 3.333416…, over the 3.333333 held by 0.01 of value: capped to the holding
        var position = new Position(0m, 3.333333m, 100m);
        var e = Succeed(new(TradeSide.Sell, null, 399.01m), 120m, position);

        Assert.Equal(3.333333m, e.Quantity);
        Assert.Equal(0m, e.QuantityAfter);
    }

    [Fact]
    public void Sell_by_amount_well_over_the_holding_is_rejected()
    {
        var position = new Position(0m, 3m, 100m);
        var error = Reject(new(TradeSide.Sell, null, 1000m), 120m, position);

        Assert.Equal("amount", error.Field);
        Assert.StartsWith("Insufficient shares", error.Message);
    }

    [Fact]
    public void Insufficient_cash()
    {
        var error = Reject(new(TradeSide.Buy, 10m, null), 100m, new Position(1000m, 0m, 0m)); // costs 1001

        Assert.Equal("quantity", error.Field);
        Assert.StartsWith("Insufficient cash", error.Message);
    }

    [Fact]
    public void Insufficient_shares()
    {
        var error = Reject(new(TradeSide.Sell, 3m, null), 100m, new Position(0m, 2m, 90m));

        Assert.Equal("quantity", error.Field);
        Assert.StartsWith("Insufficient shares", error.Message);
    }

    [Fact]
    public void Selling_without_a_holding_is_rejected()
    {
        var error = Reject(new(TradeSide.Sell, 1m, null), 100m, Empty);

        Assert.Equal("You do not hold any shares of this ETF.", error.Message);
    }

    [Fact]
    public void Sale_too_small_to_cover_the_fee()
    {
        // 1 × 0.5 = 0.50 proceeds ≤ 1.00 fee
        var error = Reject(new(TradeSide.Sell, 1m, null), 0.5m, new Position(0m, 5m, 1m));

        Assert.Equal("Sale too small to cover the fee.", error.Message);
    }

    [Fact]
    public void Quantity_is_rounded_down_to_six_decimals()
    {
        var e = Succeed(new(TradeSide.Buy, 1.23456789m, null), 100m, Empty);

        Assert.Equal(1.234567m, e.Quantity);
        Assert.Equal(124.46m, e.Total); // 123.4567 → 123.46 + 1
    }

    [Fact]
    public void Cash_is_rounded_to_cents_away_from_zero()
    {
        // 0.5 × 0.0125 = 0.00625 → 0.01
        var e = Succeed(new(TradeSide.Buy, 0.5m, null), 0.0125m, Empty);

        Assert.Equal(1.01m, e.Total);
    }

    [Fact]
    public void Quantity_rounding_to_zero_is_rejected() =>
        Assert.Equal("quantity", Reject(new(TradeSide.Buy, 0.0000001m, null), 100m, Empty).Field);

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Quantity_must_be_positive(decimal quantity) =>
        Assert.Equal("Quantity must be greater than 0.", Reject(new(TradeSide.Buy, quantity, null), 100m, Empty).Message);

    [Fact]
    public void Amount_must_cover_fee_plus_one_dollar()
    {
        var error = Reject(new(TradeSide.Buy, null, 1.99m), 100m, Empty);

        Assert.Equal("amount", error.Field);
        Assert.Equal("Amount must be at least $2.00.", error.Message);
    }

    [Fact]
    public void Exactly_one_of_quantity_and_amount()
    {
        Assert.Equal("Enter either a quantity or an amount, not both.", Reject(new(TradeSide.Buy, 1m, 100m), 100m, Empty).Message);
        Assert.Equal("Enter a quantity or an amount.", Reject(new(TradeSide.Buy, null, null), 100m, Empty).Message);
    }
}
