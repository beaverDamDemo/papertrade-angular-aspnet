using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using PaperTrade.Api.Tests.Infrastructure;

namespace PaperTrade.Api.Tests.Auth;

public class UsersEndpointsTests : IClassFixture<PaperTradeApiFactory>
{
    private readonly PaperTradeApiFactory _factory;

    public UsersEndpointsTests(PaperTradeApiFactory factory) => _factory = factory;

    [Fact]
    public async Task Users_is_forbidden_for_non_admin()
    {
        var client = await _factory.CreateUserClientAsync();

        var response = await client.GetAsync("/users");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Users_requires_authentication()
    {
        var response = await _factory.CreateClient().GetAsync("/users");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Admin_can_delete_a_user_with_their_portfolio()
    {
        var adminClient = await CreateAdminClientAsync();
        var email = $"victim-{Guid.NewGuid():N}@example.com";
        await _factory.CreateClient().RegisterAsync(email);
        var userId = 0;
        await _factory.WithDbAsync(async db => userId = (await db.Users.SingleAsync(u => u.Email == email)).Id);

        var response = await adminClient.DeleteAsync($"/users/{userId}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        await _factory.WithDbAsync(async db =>
        {
            Assert.False(await db.Users.AnyAsync(u => u.Id == userId));
            Assert.False(await db.Portfolios.AnyAsync(p => p.UserId == userId));
        });
    }

    [Fact]
    public async Task Users_is_allowed_for_admin()
    {
        var response = await (await CreateAdminClientAsync()).GetAsync("/users");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private async Task<HttpClient> CreateAdminClientAsync()
    {
        var client = _factory.CreateClient();
        var email = $"admin-{Guid.NewGuid():N}@example.com";
        await client.RegisterAsync(email);
        await _factory.WithDbAsync(async db =>
        {
            var user = await db.Users.SingleAsync(u => u.Email == email);
            user.Role = "Admin";
            await db.SaveChangesAsync();
        });
        // The role is read from the token, so log in again after the promotion
        var login = await client.PostAsJsonAsync("/auth/login", new { email, password = ApiClientExtensions.DefaultPassword });
        var auth = (await login.Content.ReadFromJsonAsync<AuthResponse>())!;
        Assert.Equal("Admin", auth.Role);
        return _factory.CreateAuthorizedClient(auth.Token);
    }
}
