using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using PaperTrade.Api.Dto;
using PaperTrade.Api.Models;
using PaperTrade.Api.Tests.Infrastructure;

namespace PaperTrade.Api.Tests.Portfolios;

/// <summary>
/// Live prices with daily closes. SPY gets made-up days (only in this in-memory database): every weekday from the
/// latest stored week for two weeks, at 101, 102, ... The other ETFs have weekly prices only.
/// </summary>
public class DailyPricesTests : IClassFixture<PaperTradeApiFactory>, IAsyncLifetime
{
    private readonly PaperTradeApiFactory _factory;
    private DateOnly _week;
    private decimal _weekClose;
    private int _spyId;

    public DailyPricesTests(PaperTradeApiFactory factory) => _factory = factory;

    public async Task InitializeAsync() => await _factory.WithDbAsync(async db =>
    {
        var spy = await db.Etfs.SingleAsync(e => e.Symbol == "SPY");
        var latest = await db.EtfPrices.Where(p => p.EtfId == spy.Id).OrderByDescending(p => p.Date).FirstAsync();
        (_spyId, _week, _weekClose) = (spy.Id, latest.Date, latest.Close);
        if (await db.EtfDailyPrices.AnyAsync())
            return;
        for (var i = 0; i < 10; i++)
            db.EtfDailyPrices.Add(new EtfDailyPrice { EtfId = spy.Id, Date = Day(i), Close = 101m + i });
        await db.SaveChangesAsync();
    });

    public Task DisposeAsync() => Task.CompletedTask;

    /// <summary>The i-th weekday from the Monday of the latest stored week.</summary>
    private DateOnly Day(int i) => _week.AddDays(i / 5 * 7 + i % 5);

    [Fact]
    public async Task Market_shows_the_latest_day_and_its_changes()
    {
        var client = _factory.CreateClient();

        var etfs = await (await client.GetAsync("/etfs")).ReadAsync<List<EtfSummaryDto>>();
        var detail = await (await client.GetAsync("/etfs/SPY")).ReadAsync<EtfDetailDto>();
        var days = await (await client.GetAsync("/etfs/spy/daily-prices")).ReadAsync<List<PricePointDto>>();

        var spy = etfs.Single(e => e.Symbol == "SPY");
        Assert.Equal((110m, Day(9), _week), (spy.LatestPrice, spy.LatestDate, spy.LatestWeek));
        Assert.Equal(Math.Round(110m / 109m - 1, 6), spy.Change1D);
        Assert.Equal(Math.Round(110m / 105m - 1, 6), spy.Change1W);
        Assert.Equal((spy.LatestPrice, spy.Change1D), (detail.LatestPrice, detail.Change1D));
        Assert.Equal(10, days.Count);
        // No daily prices: still shown at the weekly price
        var agg = etfs.Single(e => e.Symbol == "AGG");
        Assert.Equal(_week, agg.LatestDate);
        Assert.Null(agg.Change1D);
    }

    [Fact]
    public async Task Live_trades_and_valuation_use_the_latest_day_and_history_ends_there()
    {
        var client = await _factory.CreateUserClientAsync();

        var empty = await (await client.GetAsync("/portfolio/history")).ReadAsync<List<ValuePointDto>>();
        var spy = await (await client.PostAsJsonAsync("/portfolio/trades", new { symbol = "SPY", side = "Buy", quantity = 10 })).ReadAsync<TradeResultDto>();
        // AGG has only a weekly price, which is older than SPY's day
        var agg = await (await client.PostAsJsonAsync("/portfolio/trades", new { symbol = "AGG", side = "Buy", quantity = 3 })).ReadAsync<TradeResultDto>();
        var history = await (await client.GetAsync("/portfolio/history")).ReadAsync<List<ValuePointDto>>();

        Assert.Equal(10000m, Assert.Single(empty).Value);
        Assert.Equal((110m, Day(9)), (spy.Trade.Price, spy.Trade.PriceDate));
        Assert.Equal(Day(9), agg.Portfolio.ValuationDate);
        Assert.Equal(9998m, agg.Portfolio.TotalValue); // only the two fees are lost
        Assert.Equal((Day(9), agg.Portfolio.TotalValue), (history[^1].Date, history[^1].Value));
    }

    [Fact]
    public async Task A_trade_from_before_daily_prices_is_replayed_on_the_friday_its_price_is_from()
    {
        var email = $"daily-{Guid.NewGuid():N}@example.com";
        var auth = await _factory.CreateClient().RegisterAsync(email);
        await _factory.WithDbAsync(async db =>
        {
            var portfolio = await db.Portfolios.SingleAsync(p => p.User!.Email == email);
            portfolio.Cash -= _weekClose + 1m;
            db.Holdings.Add(new Holding { PortfolioId = portfolio.Id, EtfId = _spyId, Quantity = 1m, AverageCost = _weekClose + 1m });
            db.Trades.Add(new Trade
            {
                PortfolioId = portfolio.Id, EtfId = _spyId, Side = TradeSide.Buy, Quantity = 1m, Price = _weekClose,
                Fee = 1m, Total = _weekClose + 1m, PriceDate = _week, ExecutedAt = DateTime.UtcNow
            });
            await db.SaveChangesAsync();
        });
        var client = _factory.CreateAuthorizedClient(auth.Token);

        var history = await (await client.GetAsync("/portfolio/history")).ReadAsync<List<ValuePointDto>>();
        var portfolio = await (await client.GetAsync("/portfolio")).ReadAsync<PortfolioDto>();

        Assert.Equal(Enumerable.Range(4, 6).Select(Day), history.Select(p => p.Date)); // Friday, then daily
        Assert.Equal(portfolio.TotalValue, history[^1].Value);
    }

    [Fact]
    public async Task Simulations_never_see_daily_prices()
    {
        var client = await _factory.CreateUserClientAsync();
        var simulation = await (await client.PostAsJsonAsync("/simulations", new { name = "Weekly", startDate = _week.AddDays(-28) })).ReadAsync<SimulationDto>();
        simulation = await (await client.PostAsJsonAsync($"/simulations/{simulation.Id}/advance", new { weeks = 52 })).ReadAsync<SimulationDto>();

        var market = await (await client.GetAsync($"/simulations/{simulation.Id}/market")).ReadAsync<List<EtfSummaryDto>>();
        var trade = await (await client.PostAsJsonAsync($"/simulations/{simulation.Id}/trades", new { symbol = "SPY", side = "Buy", quantity = 1 })).ReadAsync<TradeResultDto>();

        Assert.Equal(_week, simulation.CurrentDate);
        var spy = market.Single(e => e.Symbol == "SPY");
        Assert.Equal((_weekClose, _week), (spy.LatestPrice, spy.LatestDate));
        Assert.Null(spy.Change1D);
        Assert.Equal(_weekClose, trade.Trade.Price);
        Assert.Equal(_week, trade.Portfolio.ValuationDate);
    }
}
