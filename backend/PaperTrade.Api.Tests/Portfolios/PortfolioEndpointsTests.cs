using System.Net;
using System.Net.Http.Json;
using PaperTrade.Api.Dto;
using PaperTrade.Api.Models;
using PaperTrade.Api.Services;
using PaperTrade.Api.Tests.Infrastructure;

namespace PaperTrade.Api.Tests.Portfolios;

/// <summary>Live portfolio endpoints against the real seed prices; expected values come from /etfs.</summary>
public class PortfolioEndpointsTests : IClassFixture<PaperTradeApiFactory>
{
    private readonly PaperTradeApiFactory _factory;

    public PortfolioEndpointsTests(PaperTradeApiFactory factory) => _factory = factory;

    private async Task<EtfDetailDto> EtfAsync(HttpClient client, string symbol) =>
        await (await client.GetAsync($"/etfs/{symbol}")).ReadAsync<EtfDetailDto>();

    private static async Task<TradeResultDto> TradeAsync(HttpClient client, object order)
    {
        var response = await client.PostJsonAsync("/portfolio/trades", order);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadAsync<TradeResultDto>();
    }

    [Fact]
    public async Task Portfolio_requires_authentication()
    {
        var response = await _factory.CreateClient().GetAsync("/portfolio");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task New_portfolio_has_starting_cash_and_no_holdings()
    {
        var client = await _factory.CreateUserClientAsync();
        var spy = await EtfAsync(client, "SPY");

        var portfolio = await (await client.GetAsync("/portfolio")).ReadAsync<PortfolioDto>();

        Assert.Equal(PortfolioKind.Live, portfolio.Kind);
        Assert.Equal("My portfolio", portfolio.Name);
        Assert.Equal(10000m, portfolio.Cash);
        Assert.Equal(10000m, portfolio.TotalValue);
        Assert.Equal(0m, portfolio.TotalReturn);
        Assert.Equal(1m, portfolio.TradeFee);
        Assert.Empty(portfolio.Holdings);
        Assert.Equal(spy.LatestDate, portfolio.ValuationDate);
    }

    [Fact]
    public async Task Buy_by_quantity_at_the_latest_price()
    {
        var client = await _factory.CreateUserClientAsync();
        var spy = await EtfAsync(client, "SPY");
        var cost = TradeCalculator.Money(2 * spy.LatestPrice) + 1m;

        var result = await TradeAsync(client, new { symbol = "spy", side = "Buy", quantity = 2 });

        Assert.Equal("SPY", result.Trade.Symbol);
        Assert.Equal(TradeSide.Buy, result.Trade.Side);
        Assert.Equal(2m, result.Trade.Quantity);
        Assert.Equal(spy.LatestPrice, result.Trade.Price);
        Assert.Equal(spy.LatestDate, result.Trade.PriceDate);
        Assert.Equal(1m, result.Trade.Fee);
        Assert.Equal(cost, result.Trade.Total);

        var p = result.Portfolio;
        Assert.Equal(10000m - cost, p.Cash);
        Assert.Equal(9999m, p.TotalValue); // only the fee is lost at an unchanged price
        var holding = Assert.Single(p.Holdings);
        Assert.Equal(2m, holding.Quantity);
        Assert.Equal(TradeCalculator.RoundPrice((2 * spy.LatestPrice + 1m) / 2), holding.AverageCost);
        Assert.Equal(TradeCalculator.Money(2 * spy.LatestPrice), holding.MarketValue);
        Assert.Equal(-1m, holding.UnrealizedPnl);
    }

    [Fact]
    public async Task Buy_by_amount_then_sell_everything_loses_two_fees()
    {
        var client = await _factory.CreateUserClientAsync();

        var buy = await TradeAsync(client, new { symbol = "AGG", side = "Buy", amount = 1000 });
        Assert.Equal(1000m, buy.Trade.Total);
        var sell = await TradeAsync(client, new { symbol = "AGG", side = "Sell", quantity = buy.Trade.Quantity });

        var p = sell.Portfolio;
        Assert.Empty(p.Holdings);
        Assert.Equal(10000m - buy.Trade.Total + sell.Trade.Total, p.Cash);
        Assert.InRange(sell.Trade.RealizedPnl!.Value, -2.01m, -1.99m);
        Assert.Equal(sell.Trade.RealizedPnl, p.RealizedPnl);
    }

    [Fact]
    public async Task Unknown_symbol_is_a_validation_problem_on_symbol()
    {
        var client = await _factory.CreateUserClientAsync();

        var response = await client.PostJsonAsync("/portfolio/trades", new { symbol = "NOPE", side = "Buy", quantity = 1 });

        Assert.Equal(["Unknown ETF 'NOPE'."], await response.ValidationErrorsAsync("symbol"));
    }

    [Fact]
    public async Task Insufficient_cash_is_a_validation_problem_on_quantity()
    {
        var client = await _factory.CreateUserClientAsync();

        var response = await client.PostJsonAsync("/portfolio/trades", new { symbol = "SPY", side = "Buy", quantity = 1000 });

        Assert.StartsWith("Insufficient cash", (await response.ValidationErrorsAsync("quantity"))[0]);
    }

    [Fact]
    public async Task Quantity_and_amount_together_are_rejected()
    {
        var client = await _factory.CreateUserClientAsync();

        var response = await client.PostJsonAsync("/portfolio/trades", new { symbol = "SPY", side = "Buy", quantity = 1, amount = 100 });

        Assert.Equal(["Enter either a quantity or an amount, not both."], await response.ValidationErrorsAsync("quantity"));
    }

    [Fact]
    public async Task Missing_side_is_rejected()
    {
        var client = await _factory.CreateUserClientAsync();

        var response = await client.PostJsonAsync("/portfolio/trades", new { symbol = "SPY", quantity = 1 });

        Assert.Equal(["Choose Buy or Sell."], await response.ValidationErrorsAsync("side"));
    }

    [Fact]
    public async Task Trades_are_paged_newest_first_and_filterable_by_symbol()
    {
        var client = await _factory.CreateUserClientAsync();
        await TradeAsync(client, new { symbol = "SPY", side = "Buy", quantity = 1 });
        await TradeAsync(client, new { symbol = "AGG", side = "Buy", quantity = 1 });
        var last = await TradeAsync(client, new { symbol = "SPY", side = "Sell", quantity = 1 });

        var page1 = await (await client.GetAsync("/portfolio/trades?page=1&pageSize=2")).ReadAsync<PagedResult<TradeDto>>();
        var page2 = await (await client.GetAsync("/portfolio/trades?page=2&pageSize=2")).ReadAsync<PagedResult<TradeDto>>();
        var agg = await (await client.GetAsync("/portfolio/trades?symbol=agg")).ReadAsync<PagedResult<TradeDto>>();

        Assert.Equal(3, page1.TotalCount);
        Assert.Equal(2, page1.Items.Count);
        Assert.Equal(last.Trade.Id, page1.Items[0].Id);
        Assert.Single(page2.Items);
        Assert.Equal("SPY", page2.Items[0].Symbol);
        Assert.Equal(1, agg.TotalCount);
        Assert.Equal("AGG", agg.Items[0].Symbol);
    }

    [Theory]
    [InlineData("page=0")]
    [InlineData("pageSize=0")]
    [InlineData("pageSize=101")]
    public async Task Invalid_paging_is_rejected(string query)
    {
        var client = await _factory.CreateUserClientAsync();

        var response = await client.GetAsync($"/portfolio/trades?{query}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Reset_restores_cash_and_deletes_holdings_and_trades()
    {
        var client = await _factory.CreateUserClientAsync();
        await TradeAsync(client, new { symbol = "GLD", side = "Buy", amount = 500 });

        var reset = await (await client.PostAsync("/portfolio/reset", null)).ReadAsync<PortfolioDto>();
        var trades = await (await client.GetAsync("/portfolio/trades")).ReadAsync<PagedResult<TradeDto>>();

        Assert.Equal(10000m, reset.Cash);
        Assert.Equal(10000m, reset.TotalValue);
        Assert.Empty(reset.Holdings);
        Assert.Equal(0m, reset.RealizedPnl);
        Assert.Equal(0, trades.TotalCount);
    }

    [Fact]
    public async Task Users_only_see_their_own_portfolio()
    {
        var alice = await _factory.CreateUserClientAsync();
        var bob = await _factory.CreateUserClientAsync();
        await TradeAsync(alice, new { symbol = "QQQ", side = "Buy", quantity = 1 });

        var bobsPortfolio = await (await bob.GetAsync("/portfolio")).ReadAsync<PortfolioDto>();
        var bobsTrades = await (await bob.GetAsync("/portfolio/trades")).ReadAsync<PagedResult<TradeDto>>();

        Assert.Equal(10000m, bobsPortfolio.Cash);
        Assert.Empty(bobsPortfolio.Holdings);
        Assert.Equal(0, bobsTrades.TotalCount);
    }

    [Fact]
    public async Task Holdings_weights_add_up_with_cash_to_one()
    {
        var client = await _factory.CreateUserClientAsync();
        await TradeAsync(client, new { symbol = "SPY", side = "Buy", amount = 3000 });
        var result = await TradeAsync(client, new { symbol = "TLT", side = "Buy", amount = 2000 });

        var p = result.Portfolio;
        Assert.Equal(2, p.Holdings.Count);
        Assert.Equal("SPY", p.Holdings[0].Symbol); // biggest first
        Assert.InRange(p.Holdings.Sum(h => h.Weight) + p.Cash / p.TotalValue, 0.9999m, 1.0001m);
        Assert.Equal(p.Cash + p.HoldingsValue, p.TotalValue);
    }
}
