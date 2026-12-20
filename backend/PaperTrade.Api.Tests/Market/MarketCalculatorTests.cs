using PaperTrade.Api.Dto;
using PaperTrade.Api.Models;
using PaperTrade.Api.Services;

namespace PaperTrade.Api.Tests.Market;

/// <summary>Uses a small, clearly fake series (TEST1) chosen so every expected value can be checked by hand.</summary>
public class MarketCalculatorTests
{
    private static readonly Etf Test1 = new()
    {
        Id = 1, Symbol = "TEST1", Name = "Fake Test Fund", AssetClass = AssetClass.Equity, Region = "US"
    };

    // 3 years: 100 -> 133.1 is +10 %/year; last year: 121 -> 133.1 is +10 %; last week: 110 -> 133.1 is +21 %
    private static readonly List<PricePointDto> Series =
    [
        new(new DateOnly(2017, 1, 2), 100m),
        new(new DateOnly(2019, 1, 4), 121m),
        new(new DateOnly(2019, 12, 30), 110m),
        new(new DateOnly(2020, 1, 6), 133.1m),
    ];

    [Fact]
    public void Change1W_compares_the_last_two_weeks() =>
        Assert.Equal(0.21m, MarketCalculator.Change1W(Series));

    [Fact]
    public void Change1W_is_null_with_a_single_week() =>
        Assert.Null(MarketCalculator.Change1W([new(new DateOnly(2020, 1, 6), 100m)]));

    [Fact]
    public void One_year_return_uses_latest_price_on_or_before_a_year_ago() =>
        Assert.Equal(0.1m, MarketCalculator.AnnualizedReturn(Series, 1));

    [Fact]
    public void Three_year_return_is_annualized() =>
        Assert.Equal(0.1m, MarketCalculator.AnnualizedReturn(Series, 3));

    [Fact]
    public void Return_is_null_when_history_is_too_short()
    {
        Assert.Null(MarketCalculator.AnnualizedReturn(Series, 5));
        Assert.Null(MarketCalculator.AnnualizedReturn(Series, 10));
    }

    [Fact]
    public void PriceAtOrBefore_handles_exact_between_and_before_start()
    {
        Assert.Equal(121m, MarketCalculator.PriceAtOrBefore(Series, new DateOnly(2019, 1, 4)));
        Assert.Equal(121m, MarketCalculator.PriceAtOrBefore(Series, new DateOnly(2019, 6, 1)));
        Assert.Equal(133.1m, MarketCalculator.PriceAtOrBefore(Series, new DateOnly(2030, 1, 1)));
        Assert.Null(MarketCalculator.PriceAtOrBefore(Series, new DateOnly(2016, 12, 31)));
    }

    [Fact]
    public void BuildDetail_fills_summary_and_history_fields()
    {
        var detail = MarketCalculator.BuildDetail(Test1, Series);

        Assert.Equal("TEST1", detail.Symbol);
        Assert.Equal(133.1m, detail.LatestPrice);
        Assert.Equal(new DateOnly(2020, 1, 6), detail.LatestDate);
        Assert.Equal(new DateOnly(2017, 1, 2), detail.FirstPriceDate);
        Assert.Equal(0.21m, detail.Change1W);
        Assert.Equal(0.1m, detail.Change1Y);
        Assert.Equal(detail.Change1Y, detail.Return1Y);
        Assert.Equal(0.1m, detail.Return3Y);
        Assert.Null(detail.Return5Y);
    }
}
