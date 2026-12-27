using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using PaperTrade.Api.Data;

namespace PaperTrade.Api.Tests.Infrastructure;

/// <summary>
/// Runs the real API in memory with the EF in-memory provider. Each factory instance (one per test class via
/// IClassFixture) gets its own database, so test classes never see each other's data.
/// </summary>
public class PaperTradeApiFactory : WebApplicationFactory<Program>
{
    public const string TestJwtSecret = "test-secret-key-that-is-at-least-32-bytes-long!";

    private readonly string _databaseName = "PaperTradeTests-" + Guid.NewGuid();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // "Testing" keeps appsettings.Development.json (local secrets, seeded admin) out of the tests
        builder.UseEnvironment("Testing");
        builder.UseSetting("UseInMemory", "true");
        builder.UseSetting("InMemoryDatabaseName", _databaseName);
        builder.UseSetting("Jwt:SecretKey", TestJwtSecret);
        builder.UseSetting("RateLimiting:AuthPermitsPerMinute", "1000");
        builder.UseSetting("PriceRefresh:DelaySeconds", "0");
        builder.UseSetting("PriceRefresh:Automatic", "false"); // tests never call Yahoo
    }

    /// <summary>Runs an action against the test database, e.g. to arrange data or promote a user.</summary>
    public async Task WithDbAsync(Func<PaperTradeDbContext, Task> action)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PaperTradeDbContext>();
        await action(db);
    }
}
