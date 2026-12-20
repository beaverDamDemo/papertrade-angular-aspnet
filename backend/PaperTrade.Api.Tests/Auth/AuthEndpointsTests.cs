using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using PaperTrade.Api.Tests.Infrastructure;

namespace PaperTrade.Api.Tests.Auth;

public class AuthEndpointsTests : IClassFixture<PaperTradeApiFactory>
{
    private readonly PaperTradeApiFactory _factory;

    public AuthEndpointsTests(PaperTradeApiFactory factory) => _factory = factory;

    [Fact]
    public async Task Register_login_profile_round_trip()
    {
        var client = _factory.CreateClient();
        var email = $"round-trip-{Guid.NewGuid():N}@example.com";

        var registered = await client.RegisterAsync(email, "roundtrip");
        Assert.False(string.IsNullOrWhiteSpace(registered.Token));
        Assert.Equal("roundtrip", registered.Username);

        var loginResponse = await client.PostAsJsonAsync("/auth/login",
            new { email, password = ApiClientExtensions.DefaultPassword });
        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);
        var login = (await loginResponse.Content.ReadFromJsonAsync<AuthResponse>())!;

        var profile = await _factory.CreateAuthorizedClient(login.Token)
            .GetFromJsonAsync<JsonElement>("/auth/profile");
        Assert.Equal("roundtrip", profile.GetProperty("username").GetString());
        Assert.Equal(email, profile.GetProperty("email").GetString());
    }

    [Fact]
    public async Task Login_with_wrong_password_returns_401_problem()
    {
        var client = _factory.CreateClient();
        var email = $"wrong-pw-{Guid.NewGuid():N}@example.com";
        await client.RegisterAsync(email);

        var response = await client.PostAsJsonAsync("/auth/login", new { email, password = "not-the-password" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Register_with_taken_email_returns_validation_problem_on_email()
    {
        var client = _factory.CreateClient();
        var email = $"taken-{Guid.NewGuid():N}@example.com";
        await client.RegisterAsync(email);

        var response = await client.PostAsJsonAsync("/auth/register", new
        {
            email,
            password = ApiClientExtensions.DefaultPassword,
            confirmPassword = ApiClientExtensions.DefaultPassword,
            username = "someone"
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(problem.GetProperty("errors").TryGetProperty("Email", out _));
    }

    [Fact]
    public async Task Profile_without_token_returns_401()
    {
        var response = await _factory.CreateClient().GetAsync("/auth/profile");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
