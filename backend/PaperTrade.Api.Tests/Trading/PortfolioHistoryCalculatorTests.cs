using PaperTrade.Api.Dto;
using PaperTrade.Api.Models;
using PaperTrade.Api.Services;

namespace PaperTrade.Api.Tests.Trading;

/// <summary>Two fake ETFs (1 = TEST1, 2 = TEST2) over four weeks; every value is worked out by hand.</summary>
public class PortfolioHistoryCalculatorTests
{
    private static readonly DateOnly W1 = new(2020, 1, 6), W2 = new(2020, 1, 13), W3 = new(2020, 1, 20), W4 = new(2020, 1, 27);
    private static readonly DateOnly[] Weeks = [W1, W2, W3, W4];

    private static readonly Dictionary<(int, DateOnly), decimal> Prices = new()
    {
        [(1, W1)] = 100m, [(1, W2)] = 110m, [(1, W3)] = 120m, [(1, W4)] = 90m,
        [(2, W1)] = 50m, [(2, W2)] = 50m, [(2, W3)] = 60m, // TEST2 has no W4 price: 60 is carried forward
    };

    private static decimal? PriceAt(int etfId, DateOnly week) => Prices.TryGetValue((etfId, week), out var p) ? p : null;

    [Fact]
    public void Replays_buys_and_sells_week_by_week()
    {
        HistoryTrade[] trades =
        [
            new(1, TradeSide.Buy, 2m, 100m, 1m, 201m, W1),   // average cost (200 + 1) / 2 = 100.5
            new(2, TradeSide.Buy, 4m, 60m, 1m, 241m, W3),    // average cost (240 + 1) / 4 = 60.25
            new(1, TradeSide.Sell, 1m, 90m, 1m, 89m, W4),
        ];

        var points = PortfolioHistoryCalculator.Build(1000m, trades, Weeks, PriceAt);

        Assert.Equal(
        [
            new ValuePointDto(W1, 999m, 799m, 201m),          // 799 + 2 × 100
            new ValuePointDto(W2, 1019m, 799m, 201m),         // 799 + 2 × 110
            new ValuePointDto(W3, 1038m, 558m, 442m),         // 558 + 2 × 120 + 4 × 60; 201 + 241
            new ValuePointDto(W4, 977m, 647m, 341.5m),        // 647 + 1 × 90 + 4 × 60; 100.5 + 241
        ], points);
    }

    [Fact]
    public void Without_trades_the_value_is_the_starting_cash()
    {
        var points = PortfolioHistoryCalculator.Build(1000m, [], [W1, W2], PriceAt);

        Assert.All(points, p => Assert.Equal(new ValuePointDto(p.Date, 1000m, 1000m, 0m), p));
    }

    [Fact]
    public void Selling_everything_leaves_only_cash()
    {
        HistoryTrade[] trades =
        [
            new(1, TradeSide.Buy, 2m, 100m, 1m, 201m, W1),
            new(1, TradeSide.Sell, 2m, 110m, 1m, 219m, W2),
        ];

        var points = PortfolioHistoryCalculator.Build(1000m, trades, Weeks, PriceAt);

        Assert.Equal(new ValuePointDto(W4, 1018m, 1018m, 0m), points[^1]); // 1000 − 201 + 219
    }
}
