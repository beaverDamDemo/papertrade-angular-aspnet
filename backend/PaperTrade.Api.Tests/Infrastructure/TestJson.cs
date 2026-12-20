using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace PaperTrade.Api.Tests.Infrastructure;

public static class TestJson
{
    /// <summary>Matches the API: camelCase, enums as strings.</summary>
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    public static async Task<T> ReadAsync<T>(this HttpResponseMessage response)
    {
        var value = await response.Content.ReadFromJsonAsync<T>(Options);
        Assert.NotNull(value);
        return value;
    }

    public static Task<HttpResponseMessage> PostJsonAsync(this HttpClient client, string url, object body) =>
        client.PostAsJsonAsync(url, body, Options);

    /// <summary>The messages of one field of a validation problem (field keys compared case-insensitively).</summary>
    public static async Task<string[]> ValidationErrorsAsync(this HttpResponseMessage response, string field)
    {
        Assert.Equal(System.Net.HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        foreach (var property in problem.GetProperty("errors").EnumerateObject())
        {
            if (string.Equals(property.Name, field, StringComparison.OrdinalIgnoreCase))
                return property.Value.EnumerateArray().Select(e => e.GetString()!).ToArray();
        }
        Assert.Fail($"No validation error for '{field}' in {problem}");
        return [];
    }
}
