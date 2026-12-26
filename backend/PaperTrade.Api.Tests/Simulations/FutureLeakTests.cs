using System.Net;
using Microsoft.EntityFrameworkCore;
using PaperTrade.Api.Dto;
using PaperTrade.Api.Models;
using PaperTrade.Api.Tests.Infrastructure;

namespace PaperTrade.Api.Tests.Simulations;

/// <summary>
/// Hard rule 3: nothing scoped to a simulation may show data after its current date. Uses the real seed prices
/// plus one fake fund, TEST1, whose (made-up) prices only start in 2010.
/// </summary>
public class FutureLeakTests : IClassFixture<PaperTradeApiFactory>, IAsyncLifetime
{
    private static readonly DateOnly Start = new(2008, 1, 7);
    private readonly PaperTradeApiFactory _factory;

    public FutureLeakTests(PaperTradeApiFactory factory) => _factory = factory;

    public async Task InitializeAsync()
    {
        _factory.CreateClient().Dispose(); // make sure the host started and seeded
        await _factory.WithDbAsync(async db =>
        {
            if (await db.Etfs.AnyAsync(e => e.Symbol == "TEST1"))
                return;
            var fake = new Etf { Symbol = "TEST1", Name = "Fake Late Fund", AssetClass = AssetClass.Equity, Region = "US", FirstPriceDate = new DateOnly(2010, 1, 4) };
            db.Etfs.Add(fake);
            await db.SaveChangesAsync();
            db.EtfPrices.AddRange(
                new EtfPrice { EtfId = fake.Id, Date = new DateOnly(2010, 1, 4), Close = 100m },
                new EtfPrice { EtfId = fake.Id, Date = new DateOnly(2010, 1, 11), Close = 110m });
            await db.SaveChangesAsync();
        });
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private async Task<decimal> CloseAsync(string symbol, DateOnly date)
    {
        decimal close = 0;
        await _factory.WithDbAsync(async db =>
            close = await db.EtfPrices.Where(p => p.Etf!.Symbol == symbol && p.Date == date).Select(p => p.Close).SingleAsync());
        return close;
    }

    private async Task<(HttpClient Client, SimulationDto Sim)> StartAsync()
    {
        var client = await _factory.CreateUserClientAsync();
        var response = await client.PostJsonAsync("/simulations", new { name = "Leak check", startDate = Start.ToString("yyyy-MM-dd") });
        return (client, await response.ReadAsync<SimulationDto>());
    }

    [Fact]
    public async Task Market_is_priced_at_the_current_date_and_hides_funds_not_listed_yet()
    {
        var (client, sim) = await StartAsync();

        var market = await (await client.GetAsync($"/simulations/{sim.Id}/market")).ReadAsync<List<EtfSummaryDto>>();

        Assert.Equal(32, market.Count); // the 12 EU funds started later
        Assert.DoesNotContain(market, e => e.Symbol == "TEST1");
        Assert.All(market, e => Assert.Equal(Start, e.LatestDate));
        Assert.Equal(await CloseAsync("SPY", Start), market.Single(e => e.Symbol == "SPY").LatestPrice);
    }

    [Fact]
    public async Task One_year_change_uses_only_data_up_to_the_current_date()
    {
        var (client, sim) = await StartAsync();
        var spyNow = await CloseAsync("SPY", Start);
        var spyYearBefore = await CloseAsync("SPY", new DateOnly(2007, 1, 1));

        var market = await (await client.GetAsync($"/simulations/{sim.Id}/market")).ReadAsync<List<EtfSummaryDto>>();

        var expected = Math.Round(spyNow / spyYearBefore - 1, 6, MidpointRounding.AwayFromZero);
        Assert.Equal(expected, market.Single(e => e.Symbol == "SPY").Change1Y);
    }

    [Theory]
    [InlineData("")]
    [InlineData("?from=2000-01-01")]
    [InlineData("?from=2000-01-01&to=2030-01-01")] // `to` is not accepted from the client
    public async Task Price_series_stop_at_the_current_date(string query)
    {
        var (client, sim) = await StartAsync();

        var prices = await (await client.GetAsync($"/simulations/{sim.Id}/etfs/SPY/prices{query}")).ReadAsync<List<PricePointDto>>();

        Assert.NotEmpty(prices);
        Assert.Equal(Start, prices[^1].Date);
        Assert.All(prices, p => Assert.True(p.Date <= Start));
    }

    [Fact]
    public async Task Prices_of_a_fund_not_listed_yet_are_empty()
    {
        var (client, sim) = await StartAsync();

        var prices = await (await client.GetAsync($"/simulations/{sim.Id}/etfs/TEST1/prices?from=2000-01-01")).ReadAsync<List<PricePointDto>>();

        Assert.Empty(prices);
    }

    [Fact]
    public async Task Trades_execute_at_the_current_week_price()
    {
        var (client, sim) = await StartAsync();

        var result = await (await client.PostJsonAsync($"/simulations/{sim.Id}/trades", new { symbol = "SPY", side = "Buy", quantity = 2 })).ReadAsync<TradeResultDto>();

        Assert.Equal(Start, result.Trade.PriceDate);
        Assert.Equal(await CloseAsync("SPY", Start), result.Trade.Price);
        Assert.Equal(Start, result.Portfolio.ValuationDate);
    }

    [Fact]
    public async Task Trading_a_fund_without_a_price_that_week_is_rejected()
    {
        var (client, sim) = await StartAsync();

        var response = await client.PostJsonAsync($"/simulations/{sim.Id}/trades", new { symbol = "TEST1", side = "Buy", quantity = 1 });

        Assert.Equal(["TEST1 has no price for the week of 2008-01-07."], await response.ValidationErrorsAsync("symbol"));
    }

    [Fact]
    public async Task Valuation_and_history_follow_the_current_date_after_advancing()
    {
        var (client, sim) = await StartAsync();
        await client.PostJsonAsync($"/simulations/{sim.Id}/trades", new { symbol = "SPY", side = "Buy", quantity = 10 });

        var advanced = await (await client.PostJsonAsync($"/simulations/{sim.Id}/advance", new { weeks = 13 })).ReadAsync<SimulationDto>();
        var history = await (await client.GetAsync($"/simulations/{sim.Id}/history")).ReadAsync<List<ValuePointDto>>();

        var now = advanced.CurrentDate;
        Assert.Equal(Start.AddDays(7 * 13), now);
        var holding = Assert.Single(advanced.Portfolio.Holdings);
        Assert.Equal(await CloseAsync("SPY", now), holding.Price);
        Assert.Equal(now, advanced.Portfolio.ValuationDate);
        Assert.Equal(14, history.Count); // start week + 13
        Assert.Equal(Start, history[0].Date);
        Assert.Equal(now, history[^1].Date);
        Assert.Equal(advanced.Portfolio.TotalValue, history[^1].Value);
    }

    [Fact]
    public async Task A_trade_for_a_week_the_simulation_already_left_is_a_conflict()
    {
        var (client, sim) = await StartAsync();
        await client.PostJsonAsync($"/simulations/{sim.Id}/advance", new { weeks = 1 });

        // Simulate a request that read the old current date before the advance
        HttpStatusCode status = default;
        await _factory.WithDbAsync(async db =>
        {
            var trading = new Api.Services.TradingService(db, Microsoft.Extensions.Options.Options.Create(new Api.Options.TradingSettings()));
            var result = await trading.ExecuteTradeAsync(sim.Id, new TradeRequestDto { Symbol = "SPY", Side = TradeSide.Buy, Quantity = 1 }, Start);
            status = (HttpStatusCode)result.Error!.Status;
        });

        Assert.Equal(HttpStatusCode.Conflict, status);
    }
}
