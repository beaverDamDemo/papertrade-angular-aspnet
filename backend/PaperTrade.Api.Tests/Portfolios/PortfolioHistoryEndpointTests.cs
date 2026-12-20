using System.Net;
using Microsoft.EntityFrameworkCore;
using PaperTrade.Api.Dto;
using PaperTrade.Api.Models;
using PaperTrade.Api.Services;
using PaperTrade.Api.Tests.Infrastructure;

namespace PaperTrade.Api.Tests.Portfolios;

public class PortfolioHistoryEndpointTests : IClassFixture<PaperTradeApiFactory>
{
    private readonly PaperTradeApiFactory _factory;

    public PortfolioHistoryEndpointTests(PaperTradeApiFactory factory) => _factory = factory;

    [Fact]
    public async Task History_requires_authentication() =>
        Assert.Equal(HttpStatusCode.Unauthorized, (await _factory.CreateClient().GetAsync("/portfolio/history")).StatusCode);

    [Fact]
    public async Task Without_trades_history_is_one_point_at_starting_cash()
    {
        var client = await _factory.CreateUserClientAsync();

        var history = await (await client.GetAsync("/portfolio/history")).ReadAsync<List<ValuePointDto>>();

        var point = Assert.Single(history);
        Assert.Equal(10000m, point.Value);
        Assert.Equal(0m, point.Invested);
    }

    [Fact]
    public async Task History_replays_an_old_trade_up_to_today_and_ends_at_the_portfolio_value()
    {
        // Arrange a buy of 10 SPY in the first week of 2020 directly in the database (live trades always use
        // the latest week, so this is the only way to get a long history here)
        var email = $"history-{Guid.NewGuid():N}@example.com";
        var auth = await _factory.CreateClient().RegisterAsync(email);
        var client = _factory.CreateAuthorizedClient(auth.Token);
        var week = new DateOnly(2020, 1, 6);
        decimal price = 0;
        await _factory.WithDbAsync(async db =>
        {
            var spy = await db.Etfs.SingleAsync(e => e.Symbol == "SPY");
            price = (await db.EtfPrices.SingleAsync(p => p.EtfId == spy.Id && p.Date == week)).Close;
            var portfolio = await db.Portfolios.SingleAsync(p => p.User!.Email == email);
            var execution = TradeCalculator.Calculate(new TradeOrder(TradeSide.Buy, 10m, null), price, 1m,
                new Position(portfolio.Cash, 0m, 0m)).Execution!;
            portfolio.Cash = execution.CashAfter;
            db.Holdings.Add(new Holding { PortfolioId = portfolio.Id, EtfId = spy.Id, Quantity = 10m, AverageCost = execution.AverageCostAfter });
            db.Trades.Add(new Trade
            {
                PortfolioId = portfolio.Id, EtfId = spy.Id, Side = TradeSide.Buy, Quantity = 10m, Price = price,
                Fee = 1m, Total = execution.Total, PriceDate = week, ExecutedAt = DateTime.UtcNow
            });
            await db.SaveChangesAsync();
        });

        var history = await (await client.GetAsync("/portfolio/history")).ReadAsync<List<ValuePointDto>>();
        var portfolioNow = await (await client.GetAsync("/portfolio")).ReadAsync<PortfolioDto>();

        Assert.Equal(week, history[0].Date);
        Assert.Equal(10000m - 1m, history[0].Value); // bought at that week's price: only the fee is lost
        Assert.Equal(portfolioNow.ValuationDate, history[^1].Date);
        Assert.Equal(portfolioNow.TotalValue, history[^1].Value);
        Assert.Equal(portfolioNow.Cash, history[^1].Cash);
        Assert.All(history.Zip(history.Skip(1)), pair => Assert.Equal(7, pair.Second.Date.DayNumber - pair.First.Date.DayNumber));
        Assert.All(history, p => Assert.Equal(TradeCalculator.Money(10m * price + 1m), p.Invested));
    }
}
