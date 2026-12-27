using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PaperTrade.Api.Dto;
using PaperTrade.Api.Models;
using PaperTrade.Api.Services.Prices;
using PaperTrade.Api.Tests.Infrastructure;

namespace PaperTrade.Api.Tests.Market;

public class WeeklyPriceAdjusterTests
{
    private static readonly DateOnly Monday = new(2020, 1, 6);

    private static List<EtfPrice> Stored() =>
        [.. new[] { 100m, 110m, 120m }.Select((c, i) => new EtfPrice { Date = Monday.AddDays(7 * i), Close = c })];

    private static List<PricePointDto> Download(params decimal[] closes) =>
        [.. closes.Select((c, i) => new PricePointDto(Monday.AddDays(7 * i), c))];

    [Fact]
    public void A_dividend_lowers_the_weeks_before_it()
    {
        var stored = Stored();

        Assert.True(WeeklyPriceAdjuster.TryAdjust(stored, Download(99m, 108.9m, 120m, 125m)));

        Assert.Equal([99m, 108.9m, 120m], stored.Select(p => p.Close));
    }

    [Fact]
    public void Rounding_differences_are_ignored()
    {
        var stored = Stored();

        Assert.True(WeeklyPriceAdjuster.TryAdjust(stored, Download(100.0001m, 109.9999m, 120m)));

        Assert.Equal([100m, 110m, 120m], stored.Select(p => p.Close));
    }

    [Theory]
    [InlineData(new double[] { 50, 55, 60 })] // a fund split
    [InlineData(new double[] { 150, 130, 120 })] // prices without dividends
    [InlineData(new double[] { 99, 108.9 })] // a week is missing
    public void A_download_that_dividends_cannot_explain_changes_nothing(double[] closes)
    {
        var stored = Stored();

        Assert.False(WeeklyPriceAdjuster.TryAdjust(stored, Download([.. closes.Select(c => (decimal)c)])));

        Assert.Equal([100m, 110m, 120m], stored.Select(p => p.Close));
    }
}

/// <summary>The same through a real refresh, with a fake downloader.</summary>
public class WeeklyPriceRefreshTests : IClassFixture<WeeklyPriceRefreshTests.Factory>
{
    public class FakeDownloader : IPriceDownloader
    {
        public List<PricePointDto> Spy { get; set; } = [];

        public Task<IReadOnlyList<PricePointDto>?> DownloadAsync(string symbol, DateOnly today, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<PricePointDto>?>(symbol == "SPY" ? Spy : []);

        public Task<DailyDownload?> DownloadDailyAsync(string symbol, DateOnly from, CancellationToken ct = default) =>
            Task.FromResult<DailyDownload?>(new DailyDownload([], []));
    }

    public class Factory : PaperTradeApiFactory
    {
        public FakeDownloader Downloader { get; } = new();

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.ConfigureTestServices(services => services.AddSingleton<IPriceDownloader>(Downloader));
        }
    }

    private readonly Factory _factory;

    public WeeklyPriceRefreshTests(Factory factory) => _factory = factory;

    [Fact]
    public async Task Refresh_adjusts_stored_weeks_together_with_the_new_one()
    {
        var before = await SpyAsync();
        var newWeek = new PricePointDto(before[^1].Date.AddDays(7), before[^1].Close);
        _factory.Downloader.Spy = [.. before.Select(p => new PricePointDto(p.Date, Math.Round(p.Close * 0.99m, 4))), newWeek];

        PriceRefreshResultDto result;
        using (var scope = _factory.Services.CreateScope())
            result = await scope.ServiceProvider.GetRequiredService<IPriceAdminService>().RefreshAsync();

        var spy = result.Items.Single(i => i.Symbol == "SPY");
        Assert.Equal((1, null), (spy.AddedWeeks, spy.Error));
        Assert.Equal(_factory.Downloader.Spy, await SpyAsync());
    }

    private async Task<List<PricePointDto>> SpyAsync()
    {
        List<PricePointDto> prices = [];
        await _factory.WithDbAsync(async db => prices = await db.EtfPrices
            .Where(p => p.Etf!.Symbol == "SPY").OrderBy(p => p.Date).Select(p => new PricePointDto(p.Date, p.Close)).ToListAsync());
        return prices;
    }
}
