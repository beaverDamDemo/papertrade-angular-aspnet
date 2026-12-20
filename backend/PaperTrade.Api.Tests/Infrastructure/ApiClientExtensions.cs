using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace PaperTrade.Api.Tests.Infrastructure;

public record AuthResponse(string Token, string Username, string Role);

public static class ApiClientExtensions
{
    public const string DefaultPassword = "secret123";

    /// <summary>Registers a new user and returns the auth response; fails the test if registration fails.</summary>
    public static async Task<AuthResponse> RegisterAsync(this HttpClient client, string? email = null, string? username = null)
    {
        email ??= $"user-{Guid.NewGuid():N}@example.com";
        username ??= "user" + Guid.NewGuid().ToString("N")[..8];
        var response = await client.PostAsJsonAsync("/auth/register", new
        {
            email,
            password = DefaultPassword,
            confirmPassword = DefaultPassword,
            username
        });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<AuthResponse>())!;
    }

    /// <summary>Creates a client that sends the given bearer token.</summary>
    public static HttpClient CreateAuthorizedClient(this PaperTradeApiFactory factory, string token)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    /// <summary>Registers a fresh user and returns a client authorized as them.</summary>
    public static async Task<HttpClient> CreateUserClientAsync(this PaperTradeApiFactory factory)
    {
        var auth = await factory.CreateClient().RegisterAsync();
        return factory.CreateAuthorizedClient(auth.Token);
    }
}
