using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using PaperTrade.Api.Dto;
using PaperTrade.Api.Services.Prices;
using PaperTrade.Api.Tests.Infrastructure;

namespace PaperTrade.Api.Tests.Portfolios;

/// <summary>Dividends of live portfolios, with made-up prices and dividends of SPY from a fake downloader.</summary>
public class DividendsTests
{
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.UtcNow);
    private static readonly DateOnly Before = Today.AddDays(-4);
    private static readonly DateOnly ExDate = Today.AddDays(-3);

    private class FakeDownloader : IPriceDownloader
    {
        public DailyDownload Spy { get; set; } = new([], []);

        public Task<IReadOnlyList<PricePointDto>?> DownloadAsync(string symbol, DateOnly today, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<PricePointDto>?>([]);

        public Task<DailyDownload?> DownloadDailyAsync(string symbol, DateOnly from, CancellationToken ct = default) =>
            Task.FromResult<DailyDownload?>(symbol == "SPY" ? Spy : new([], []));
    }

    private class Factory(string dividendsFrom = "2020-01-01") : PaperTradeApiFactory
    {
        public FakeDownloader Downloader { get; } = new();

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.UseSetting("Trading:DividendsFrom", dividendsFrom);
            builder.ConfigureTestServices(services => services.AddSingleton<IPriceDownloader>(Downloader));
        }

        public async Task UpdateAsync(DailyDownload spy)
        {
            Downloader.Spy = spy;
            using var scope = Services.CreateScope();
            await scope.ServiceProvider.GetRequiredService<IPriceAdminService>().RefreshAsync();
        }
    }

    private static readonly DailyDownload DayBefore = new([new(Before, 100m)], []);
    /// <summary>The dividend is announced, but the ex-date has no close yet.</summary>
    private static readonly DailyDownload Announced = DayBefore with { Dividends = [new(ExDate, 1.5m)] };
    private static readonly DailyDownload ExDay = Announced with { Days = [new(Before, 100m), new(ExDate, 98.5m)] };

    private static async Task<PortfolioDto> TradeAsync(HttpClient client, string side, decimal quantity) =>
        (await (await client.PostAsJsonAsync("/portfolio/trades", new { symbol = "SPY", side, quantity })).ReadAsync<TradeResultDto>()).Portfolio;

    private static async Task<T> GetAsync<T>(HttpClient client, string url) => await (await client.GetAsync(url)).ReadAsync<T>();

    [Fact]
    public async Task Shares_held_before_the_ex_date_are_paid_once_when_its_close_is_in()
    {
        using var factory = new Factory();
        await factory.UpdateAsync(DayBefore);
        var client = await factory.CreateUserClientAsync();
        await TradeAsync(client, "Buy", 10);

        await factory.UpdateAsync(Announced);
        Assert.Equal(0m, (await GetAsync<PortfolioDto>(client, "/portfolio")).Dividends);
        // Still possible at the old price, so these 4 shares do not earn the dividend
        await TradeAsync(client, "Sell", 4);

        await factory.UpdateAsync(ExDay);
        await factory.UpdateAsync(ExDay);

        var portfolio = await GetAsync<PortfolioDto>(client, "/portfolio");
        var dividend = Assert.Single(await GetAsync<List<DividendDto>>(client, "/portfolio/dividends"));
        Assert.Equal(("SPY", ExDate, 6m, 1.5m, 9m), (dividend.Symbol, dividend.ExDate, dividend.Quantity, dividend.AmountPerShare, dividend.Total));
        Assert.Equal(9m, portfolio.Dividends);
        Assert.Equal(9998m, portfolio.TotalValue); // the price fell by exactly the dividend: only two fees are lost
        Assert.Equal(portfolio.TotalValue - 10000m, portfolio.UnrealizedPnl + portfolio.RealizedPnl + portfolio.Dividends);
        var history = await GetAsync<List<ValuePointDto>>(client, "/portfolio/history");
        Assert.Equal([(Before, 9998m), (ExDate, 9998m)], history.Select(p => (p.Date, p.Value)));
    }

    [Fact]
    public async Task Buying_from_the_ex_date_on_earns_nothing_and_selling_then_keeps_the_dividend()
    {
        using var factory = new Factory();
        await factory.UpdateAsync(DayBefore);
        var holder = await factory.CreateUserClientAsync();
        await TradeAsync(holder, "Buy", 10);
        // The close arrives first and the dividend only with a later update
        await factory.UpdateAsync(ExDay with { Dividends = [] });
        await TradeAsync(holder, "Sell", 10);
        var late = await factory.CreateUserClientAsync();
        await TradeAsync(late, "Buy", 10);

        await factory.UpdateAsync(ExDay);

        Assert.Equal(15m, (await GetAsync<PortfolioDto>(holder, "/portfolio")).Dividends);
        Assert.Equal(0m, (await GetAsync<PortfolioDto>(late, "/portfolio")).Dividends);
    }

    [Fact]
    public async Task Reset_removes_dividends_and_they_are_not_paid_again()
    {
        using var factory = new Factory();
        await factory.UpdateAsync(DayBefore);
        var client = await factory.CreateUserClientAsync();
        await TradeAsync(client, "Buy", 10);
        await factory.UpdateAsync(ExDay);

        var reset = await (await client.PostAsync("/portfolio/reset", null)).ReadAsync<PortfolioDto>();
        await factory.UpdateAsync(ExDay);

        Assert.Equal((10000m, 0m), (reset.Cash, reset.Dividends));
        Assert.Equal(10000m, (await GetAsync<PortfolioDto>(client, "/portfolio")).Cash);
        Assert.Empty(await GetAsync<List<DividendDto>>(client, "/portfolio/dividends"));
    }

    [Fact]
    public async Task Dividends_before_the_start_date_are_not_paid()
    {
        using var factory = new Factory(Today.ToString("yyyy-MM-dd"));
        await factory.UpdateAsync(DayBefore);
        var client = await factory.CreateUserClientAsync();
        await TradeAsync(client, "Buy", 10);

        await factory.UpdateAsync(ExDay);

        Assert.Equal(0m, (await GetAsync<PortfolioDto>(client, "/portfolio")).Dividends);
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync("/portfolio/dividends")).StatusCode);
    }
}
