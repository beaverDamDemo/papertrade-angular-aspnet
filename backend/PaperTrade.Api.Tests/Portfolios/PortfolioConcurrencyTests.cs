using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PaperTrade.Api.Data;
using PaperTrade.Api.Tests.Infrastructure;

namespace PaperTrade.Api.Tests.Portfolios;

public class PortfolioConcurrencyTests : IClassFixture<PaperTradeApiFactory>
{
    private readonly PaperTradeApiFactory _factory;

    public PortfolioConcurrencyTests(PaperTradeApiFactory factory) => _factory = factory;

    [Fact]
    public async Task Stale_portfolio_write_is_rejected_by_the_version_token()
    {
        var email = $"race-{Guid.NewGuid():N}@example.com";
        await _factory.CreateClient().RegisterAsync(email);

        using var scopeA = _factory.Services.CreateScope();
        using var scopeB = _factory.Services.CreateScope();
        var dbA = scopeA.ServiceProvider.GetRequiredService<PaperTradeDbContext>();
        var dbB = scopeB.ServiceProvider.GetRequiredService<PaperTradeDbContext>();
        var a = await dbA.Portfolios.SingleAsync(p => p.User!.Email == email);
        var b = await dbB.Portfolios.SingleAsync(p => p.User!.Email == email);

        b.Cash -= 100m;
        b.Version = Guid.NewGuid();
        await dbB.SaveChangesAsync();

        a.Cash -= 50m;
        a.Version = Guid.NewGuid();
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => dbA.SaveChangesAsync());
    }
}
