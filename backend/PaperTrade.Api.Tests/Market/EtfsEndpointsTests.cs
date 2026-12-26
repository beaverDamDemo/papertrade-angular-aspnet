using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using PaperTrade.Api.Dto;
using PaperTrade.Api.Tests.Infrastructure;

namespace PaperTrade.Api.Tests.Market;

/// <summary>Runs against the real seed data (Data/Seed is copied to the test output).</summary>
public class EtfsEndpointsTests : IClassFixture<PaperTradeApiFactory>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly HttpClient _client;

    public EtfsEndpointsTests(PaperTradeApiFactory factory) => _client = factory.CreateClient();

    [Fact]
    public async Task List_is_public_and_contains_the_seeded_universe()
    {
        var etfs = await _client.GetFromJsonAsync<List<EtfSummaryDto>>("/etfs", Json);

        Assert.NotNull(etfs);
        Assert.Equal(44, etfs.Count);
        Assert.Equal(etfs.Select(e => e.Symbol).Order(), etfs.Select(e => e.Symbol));
        Assert.All(etfs, e =>
        {
            Assert.True(e.LatestPrice > 0);
            Assert.NotNull(e.Change1W);
            Assert.NotNull(e.Change1Y);
        });
    }

    [Fact]
    public async Task Enums_are_serialized_as_strings()
    {
        var raw = await _client.GetFromJsonAsync<JsonElement>("/etfs/gld");

        Assert.Equal("Commodity", raw.GetProperty("assetClass").GetString());
    }

    [Fact]
    public async Task Detail_is_case_insensitive_and_has_long_term_returns()
    {
        var spy = await _client.GetFromJsonAsync<EtfDetailDto>("/etfs/spy", Json);

        Assert.NotNull(spy);
        Assert.Equal("SPY", spy.Symbol);
        Assert.Equal(new DateOnly(2000, 1, 3), spy.FirstPriceDate);
        Assert.NotNull(spy.Return10Y);
        Assert.Equal(spy.Change1Y, spy.Return1Y);
    }

    [Fact]
    public async Task Unknown_symbol_returns_404_problem()
    {
        var detail = await _client.GetAsync("/etfs/NOPE");
        var prices = await _client.GetAsync("/etfs/NOPE/prices");

        Assert.Equal(HttpStatusCode.NotFound, detail.StatusCode);
        Assert.Equal("application/problem+json", detail.Content.Headers.ContentType?.MediaType);
        Assert.Equal(HttpStatusCode.NotFound, prices.StatusCode);
    }

    [Fact]
    public async Task Prices_default_to_the_last_five_years_and_end_at_the_latest_price()
    {
        var spy = await _client.GetFromJsonAsync<EtfDetailDto>("/etfs/SPY", Json);
        var prices = await _client.GetFromJsonAsync<List<PricePointDto>>("/etfs/SPY/prices", Json);

        Assert.NotNull(prices);
        Assert.Equal(spy!.LatestDate, prices[^1].Date);
        Assert.Equal(spy.LatestPrice, prices[^1].Close);
        Assert.True(prices[0].Date >= spy.LatestDate.AddYears(-5));
        Assert.True(prices[0].Date <= spy.LatestDate.AddYears(-5).AddDays(7));
        Assert.Equal(prices.OrderBy(p => p.Date).Select(p => p.Date), prices.Select(p => p.Date));
    }

    [Fact]
    public async Task Prices_respect_from_and_to()
    {
        var prices = await _client.GetFromJsonAsync<List<PricePointDto>>("/etfs/SPY/prices?from=2008-01-01&to=2008-12-31", Json);

        Assert.NotNull(prices);
        Assert.InRange(prices.Count, 52, 53);
        Assert.All(prices, p => Assert.Equal(2008, p.Date.Year));
    }

    [Fact]
    public async Task Prices_with_from_after_to_is_a_validation_problem()
    {
        var response = await _client.GetAsync("/etfs/SPY/prices?from=2010-01-01&to=2009-01-01");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(problem.GetProperty("errors").TryGetProperty("from", out _));
    }
}
