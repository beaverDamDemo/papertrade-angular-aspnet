using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using PaperTrade.Api.Data;
using PaperTrade.Api.Models;

namespace PaperTrade.Api.Tests.Market;

public class PriceSeederTests : IDisposable
{
    private readonly string _seedDir = Path.Combine(Path.GetTempPath(), "papertrade-seed-" + Guid.NewGuid().ToString("N"));
    private readonly ServiceProvider _services;

    public PriceSeederTests()
    {
        Directory.CreateDirectory(Path.Combine(_seedDir, "prices"));
        File.WriteAllText(Path.Combine(_seedDir, "etfs.json"),
            """[ { "symbol": "TEST1", "name": "Fake Test Fund", "assetClass": "Equity", "region": "US" } ]""");
        WriteCsv("2020-01-06,100", "2020-01-13,110");

        var dbName = "seeder-" + Guid.NewGuid();
        _services = new ServiceCollection()
            .AddDbContext<PaperTradeDbContext>(o => o.UseInMemoryDatabase(dbName))
            .BuildServiceProvider();
    }

    private void WriteCsv(params string[] rows) =>
        File.WriteAllText(Path.Combine(_seedDir, "prices", "TEST1.csv"), "date,close\r\n" + string.Join("\r\n", rows) + "\r\n");

    private async Task<(Etf Etf, List<EtfPrice> Prices)> ReadAsync()
    {
        using var scope = _services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PaperTradeDbContext>();
        var etf = await db.Etfs.SingleAsync();
        var prices = await db.EtfPrices.OrderBy(p => p.Date).ToListAsync();
        return (etf, prices);
    }

    [Fact]
    public async Task Seeds_etfs_and_prices_into_an_empty_database()
    {
        await PriceSeeder.SeedAsync(_services, NullLogger.Instance, _seedDir);

        var (etf, prices) = await ReadAsync();
        Assert.Equal("TEST1", etf.Symbol);
        Assert.Equal(AssetClass.Equity, etf.AssetClass);
        Assert.Equal(new DateOnly(2020, 1, 6), etf.FirstPriceDate);
        Assert.Equal([100m, 110m], prices.Select(p => p.Close));
    }

    [Fact]
    public async Task Second_run_appends_only_newer_weeks()
    {
        await PriceSeeder.SeedAsync(_services, NullLogger.Instance, _seedDir);
        // A changed old value must not be re-inserted; only the new week is added
        WriteCsv("2020-01-06,999", "2020-01-13,110", "2020-01-20,99");

        await PriceSeeder.SeedAsync(_services, NullLogger.Instance, _seedDir);

        var (_, prices) = await ReadAsync();
        Assert.Equal([100m, 110m, 99m], prices.Select(p => p.Close));
    }

    [Fact]
    public async Task Missing_seed_directory_is_logged_not_thrown()
    {
        await PriceSeeder.SeedAsync(_services, NullLogger.Instance, Path.Combine(_seedDir, "nope"));

        using var scope = _services.CreateScope();
        Assert.False(await scope.ServiceProvider.GetRequiredService<PaperTradeDbContext>().Etfs.AnyAsync());
    }

    public void Dispose()
    {
        _services.Dispose();
        Directory.Delete(_seedDir, recursive: true);
    }
}
