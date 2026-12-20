using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PaperTrade.Api.Models;
using PaperTrade.Api.Services;
using PaperTrade.Api.Tests.Infrastructure;

namespace PaperTrade.Api.Tests.Portfolios;

public class LivePortfolioCreationTests : IClassFixture<PaperTradeApiFactory>
{
    private readonly PaperTradeApiFactory _factory;

    public LivePortfolioCreationTests(PaperTradeApiFactory factory) => _factory = factory;

    [Fact]
    public async Task Register_creates_one_live_portfolio_with_starting_cash_and_returns_role()
    {
        var email = $"live-{Guid.NewGuid():N}@example.com";
        var auth = await _factory.CreateClient().RegisterAsync(email);

        Assert.Equal("User", auth.Role);
        await _factory.WithDbAsync(async db =>
        {
            var portfolios = await db.Portfolios.Where(p => p.User!.Email == email).ToListAsync();
            var live = Assert.Single(portfolios);
            Assert.Equal(PortfolioKind.Live, live.Kind);
            Assert.Equal("My portfolio", live.Name);
            Assert.Equal(10000m, live.Cash);
            Assert.Equal(10000m, live.StartingCash);
        });
    }

    [Fact]
    public async Task Users_without_a_portfolio_get_one_lazily_and_only_once()
    {
        var userId = 0;
        await _factory.WithDbAsync(async db =>
        {
            var user = new User { Email = $"lazy-{Guid.NewGuid():N}@example.com", Username = "lazy", PasswordHash = "x" };
            db.Users.Add(user);
            await db.SaveChangesAsync();
            userId = user.Id;
        });

        using var scope = _factory.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IPortfolioService>();
        var first = await service.GetOrCreateLiveAsync(userId);
        var second = await service.GetOrCreateLiveAsync(userId);

        Assert.Equal(first.Id, second.Id);
        Assert.Equal(10000m, first.Cash);
        await _factory.WithDbAsync(async db =>
            Assert.Equal(1, await db.Portfolios.CountAsync(p => p.UserId == userId)));
    }

    [Fact]
    public async Task Login_returns_role()
    {
        var client = _factory.CreateClient();
        var email = $"role-{Guid.NewGuid():N}@example.com";
        await client.RegisterAsync(email);

        var response = await client.PostAsJsonAsync("/auth/login", new { email, password = ApiClientExtensions.DefaultPassword });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("User", (await response.Content.ReadFromJsonAsync<AuthResponse>())!.Role);
    }
}
