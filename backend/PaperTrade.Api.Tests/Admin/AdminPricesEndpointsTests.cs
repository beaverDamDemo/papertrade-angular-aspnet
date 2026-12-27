using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PaperTrade.Api.Dto;
using PaperTrade.Api.Services.Prices;
using PaperTrade.Api.Tests.Infrastructure;

namespace PaperTrade.Api.Tests.Admin;

/// <summary>
/// /admin/prices with a fake downloader, so tests never call Yahoo. The fake "new weeks" exist only in this
/// test's in-memory database.
/// </summary>
public class AdminPricesEndpointsTests : IClassFixture<AdminPricesEndpointsTests.FakeDownloadFactory>
{
    /// <summary>SPY gets two new (made-up) weeks after its latest stored one, AGG fails, the rest have nothing new.</summary>
    public class FakeDownloader : IPriceDownloader
    {
        public DateOnly SpyLatest { get; set; }

        public Task<IReadOnlyList<PricePointDto>?> DownloadAsync(string symbol, DateOnly today, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<PricePointDto>?>(symbol switch
            {
                // One stored week (must not be duplicated) and two new ones
                "SPY" => [new(SpyLatest, 1m), new(SpyLatest.AddDays(7), 2m), new(SpyLatest.AddDays(14), 3m)],
                "AGG" => null,
                _ => []
            });

        /// <summary>SPY gets two (made-up) days, one of them on every call; AGG fails.</summary>
        public Task<DailyDownload?> DownloadDailyAsync(string symbol, DateOnly from, CancellationToken ct = default) =>
            Task.FromResult(symbol switch
            {
                "SPY" => new DailyDownload([new(SpyLatest.AddDays(1), 5m), new(SpyLatest.AddDays(2), 6m)], []),
                "AGG" => null,
                _ => new DailyDownload([], [])
            });
    }

    public class FakeDownloadFactory : PaperTradeApiFactory
    {
        public FakeDownloader Downloader { get; } = new();

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.ConfigureTestServices(services => services.AddSingleton<IPriceDownloader>(Downloader));
        }
    }

    private readonly FakeDownloadFactory _factory;

    public AdminPricesEndpointsTests(FakeDownloadFactory factory) => _factory = factory;

    [Fact]
    public async Task Admin_endpoints_are_for_admins_only()
    {
        var user = await _factory.CreateUserClientAsync();

        Assert.Equal(HttpStatusCode.Unauthorized, (await _factory.CreateClient().GetAsync("/admin/prices/status")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await user.GetAsync("/admin/prices/status")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await user.PostAsync("/admin/prices/refresh", null)).StatusCode);
    }

    [Fact]
    public async Task Status_lists_every_etf_with_its_stored_range()
    {
        var admin = await _factory.CreateAdminClientAsync();

        var status = await (await admin.GetAsync("/admin/prices/status")).ReadAsync<List<PriceStatusDto>>();

        Assert.Equal(44, status.Count);
        var agg = status.Single(s => s.Symbol == "AGG");
        int count = 0;
        await _factory.WithDbAsync(async db => count = await db.EtfPrices.CountAsync(p => p.Etf!.Symbol == "AGG"));
        Assert.Equal(count, agg.Count);
        Assert.True(agg.FirstDate < agg.LatestDate);
    }

    [Fact]
    public async Task Refresh_appends_only_new_weeks_reports_failures_and_is_limited_to_once_per_10_minutes()
    {
        var admin = await _factory.CreateAdminClientAsync();
        await _factory.WithDbAsync(async db =>
            _factory.Downloader.SpyLatest = await db.EtfPrices.Where(p => p.Etf!.Symbol == "SPY").MaxAsync(p => p.Date));
        var spyLatest = _factory.Downloader.SpyLatest;

        var response = await admin.PostAsync("/admin/prices/refresh", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.ReadAsync<PriceRefreshResultDto>();
        Assert.Equal(2, result.AddedWeeks);
        Assert.Equal(2, result.AddedDays);
        Assert.Equal(44, result.Items.Count);
        var spy = result.Items.Single(i => i.Symbol == "SPY");
        Assert.Equal(2, spy.AddedWeeks);
        Assert.Equal(2, spy.AddedDays);
        Assert.Equal(spyLatest.AddDays(2), spy.LatestDay);
        Assert.Equal(spyLatest.AddDays(14), spy.LatestDate);
        Assert.Equal("Download failed.", result.Items.Single(i => i.Symbol == "AGG").Error);
        await _factory.WithDbAsync(async db =>
        {
            var stored = await db.EtfPrices.Where(p => p.Etf!.Symbol == "SPY" && p.Date >= spyLatest).OrderBy(p => p.Date).ToListAsync();
            Assert.Equal(3, stored.Count);
            Assert.NotEqual(1m, stored[0].Close); // a download that does not fit the stored weeks never overwrites them
        });

        // The automatic update runs the same code again: nothing is stored twice
        using (var scope = _factory.Services.CreateScope())
        {
            var second = await scope.ServiceProvider.GetRequiredService<IPriceAdminService>().RefreshAsync(onlyDueWeeks: true);
            Assert.Equal((0, 0), (second.AddedWeeks, second.AddedDays));
        }

        var again = await admin.PostAsync("/admin/prices/refresh", null);
        Assert.Equal(HttpStatusCode.TooManyRequests, again.StatusCode);
    }
}
