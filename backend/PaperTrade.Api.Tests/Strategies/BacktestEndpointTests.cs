using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using PaperTrade.Api.Dto;
using PaperTrade.Api.Tests.Infrastructure;

namespace PaperTrade.Api.Tests.Strategies;

/// <summary>POST /strategies/backtest against the real seed prices.</summary>
public class BacktestEndpointTests : IClassFixture<PaperTradeApiFactory>
{
    private readonly PaperTradeApiFactory _factory;

    public BacktestEndpointTests(PaperTradeApiFactory factory) => _factory = factory;

    private static object LumpSum6040(string name = "Lump sum 60/40") => new
    {
        name,
        initialAmount = 10000,
        monthlyContribution = 0,
        allocation = new[] { new { symbol = "SPY", weight = 0.6 }, new { symbol = "AGG", weight = 0.4 } },
        rebalance = "Yearly",
        feePerTrade = 1.0,
        annualFeePercent = 0.1
    };

    [Fact]
    public async Task Backtest_requires_authentication()
    {
        var response = await _factory.CreateClient().PostJsonAsync("/strategies/backtest",
            new { startDate = "2008-01-07", endDate = "2018-01-01", scenarios = new[] { LumpSum6040() } });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Runs_the_spec_example_on_real_prices()
    {
        var client = await _factory.CreateUserClientAsync();
        var monthly = new
        {
            name = "Monthly 60/40",
            initialAmount = 0,
            monthlyContribution = 100,
            allocation = new[] { new { symbol = "spy", weight = 0.6 }, new { symbol = "AGG", weight = 0.4 } },
            rebalance = "None",
            feePerTrade = 0,
            annualFeePercent = 0
        };

        var response = await client.PostJsonAsync("/strategies/backtest",
            new { startDate = "2008-01-07", endDate = "2018-01-01", scenarios = new[] { LumpSum6040(), monthly } });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.ReadAsync<BacktestResultDto>();
        Assert.Equal(new DateOnly(2008, 1, 7), result.StartDate);
        Assert.Equal(new DateOnly(2018, 1, 1), result.EndDate);
        Assert.Equal(2, result.Scenarios.Count);

        var lump = result.Scenarios[0];
        int weeks = 0;
        await _factory.WithDbAsync(async db => weeks = await db.EtfPrices.CountAsync(p => p.Etf!.Symbol == "SPY" && p.Date >= result.StartDate && p.Date <= result.EndDate));
        Assert.Equal(weeks, lump.Series.Count);
        Assert.Equal(10000m, lump.Summary.TotalInvested);
        Assert.True(lump.Summary.FinalValue > 10000m); // a decade of 60/40 from 2008 still grew
        Assert.True(lump.Summary.MaxDrawdown < -0.2m); // but went through the 2008–09 crash
        Assert.True(lump.Summary.TotalFundFees > 0);
        Assert.InRange(lump.Summary.TradeCount, 3, 2 + 2 * 10); // 2 initial buys + up to 2 trades at each of 10 new years

        var dca = result.Scenarios[1];
        Assert.Equal(12100m, dca.Summary.TotalInvested); // Jan 2008 … Jan 2018 = 121 months × 100
        Assert.Equal(0m, dca.Summary.TotalTradeFees);
    }

    [Fact]
    public async Task Annotation_and_engine_errors_are_validation_problems()
    {
        var client = await _factory.CreateUserClientAsync();
        var bad = new
        {
            name = "Bad",
            initialAmount = 1000,
            allocation = new[] { new { symbol = "SPY", weight = 0.5 }, new { symbol = "NOPE", weight = 0.2 } },
            rebalance = "None",
            feePerTrade = 0,
            annualFeePercent = 0
        };

        var engine = await client.PostJsonAsync("/strategies/backtest", new { startDate = "2008-01-07", endDate = "2018-01-01", scenarios = new[] { bad } });
        var annotations = await client.PostJsonAsync("/strategies/backtest", new { startDate = "2008-01-07", endDate = "2018-01-01", scenarios = Array.Empty<object>() });

        Assert.Equal(["Weights must add up to 100%.", "Unknown ETF: NOPE."], await engine.ValidationErrorsAsync("Scenarios[0].Allocation"));
        Assert.Equal(["Add at least one scenario."], await annotations.ValidationErrorsAsync("Scenarios"));
    }
}

/// <summary>The Backtest rate limit counts per user, with a tiny limit so the test is quick.</summary>
public class BacktestRateLimitTests : IClassFixture<BacktestRateLimitTests.LowLimitFactory>
{
    public class LowLimitFactory : PaperTradeApiFactory
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.UseSetting("RateLimiting:BacktestPermitsPerMinute", "2");
        }
    }

    private readonly LowLimitFactory _factory;

    public BacktestRateLimitTests(LowLimitFactory factory) => _factory = factory;

    [Fact]
    public async Task Third_backtest_in_a_minute_is_rejected_but_another_user_is_not_affected()
    {
        var first = await _factory.CreateUserClientAsync();
        var second = await _factory.CreateUserClientAsync();
        var body = new
        {
            startDate = "2010-01-04",
            endDate = "2011-01-03",
            scenarios = new[] { new { name = "S", initialAmount = 1000, allocation = new[] { new { symbol = "SPY", weight = 1.0 } } } }
        };

        Assert.Equal(HttpStatusCode.OK, (await first.PostJsonAsync("/strategies/backtest", body)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await first.PostJsonAsync("/strategies/backtest", body)).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await first.PostJsonAsync("/strategies/backtest", body)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await second.PostJsonAsync("/strategies/backtest", body)).StatusCode);
    }
}
