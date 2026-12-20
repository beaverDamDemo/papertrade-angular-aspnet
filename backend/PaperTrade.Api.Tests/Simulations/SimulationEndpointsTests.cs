using System.Net;
using Microsoft.EntityFrameworkCore;
using PaperTrade.Api.Dto;
using PaperTrade.Api.Models;
using PaperTrade.Api.Tests.Infrastructure;

namespace PaperTrade.Api.Tests.Simulations;

/// <summary>Creating, listing, advancing and deleting simulations against the real seed prices.</summary>
public class SimulationEndpointsTests : IClassFixture<PaperTradeApiFactory>
{
    private readonly PaperTradeApiFactory _factory;

    public SimulationEndpointsTests(PaperTradeApiFactory factory) => _factory = factory;

    private static async Task<SimulationDto> CreateAsync(HttpClient client, string startDate, string name = "Test run")
    {
        var response = await client.PostJsonAsync("/simulations", new { name, startDate });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.ReadAsync<SimulationDto>();
    }

    private async Task<DateOnly> LatestPriceDateAsync()
    {
        DateOnly latest = default;
        await _factory.WithDbAsync(async db => latest = await db.EtfPrices.MaxAsync(p => p.Date));
        return latest;
    }

    [Fact]
    public async Task Simulations_require_authentication() =>
        Assert.Equal(HttpStatusCode.Unauthorized, (await _factory.CreateClient().GetAsync("/simulations")).StatusCode);

    [Fact]
    public async Task Create_snaps_the_start_to_the_first_price_week()
    {
        var client = await _factory.CreateUserClientAsync();

        var sim = await CreateAsync(client, "2008-01-01", "  Crisis  "); // a Tuesday; first price week is Monday 7 Jan

        Assert.Equal("Crisis", sim.Name);
        Assert.Equal(new DateOnly(2008, 1, 7), sim.StartDate);
        Assert.Equal(sim.StartDate, sim.CurrentDate);
        Assert.False(sim.IsFinished);
        Assert.Equal(PortfolioKind.TimeMachine, sim.Portfolio.Kind);
        Assert.Equal(10000m, sim.Portfolio.Cash);
        Assert.Equal(sim.CurrentDate, sim.Portfolio.ValuationDate);
    }

    [Theory]
    [InlineData("2005-12-30")]
    [InlineData("2099-01-01")]
    public async Task Start_date_outside_the_allowed_range_is_rejected(string startDate)
    {
        var client = await _factory.CreateUserClientAsync();

        var response = await client.PostJsonAsync("/simulations", new { name = "x", startDate });

        Assert.StartsWith("Start date must be between 2006-01-02 and", (await response.ValidationErrorsAsync("startDate"))[0]);
    }

    [Fact]
    public async Task Start_date_less_than_four_weeks_before_the_end_is_rejected()
    {
        var client = await _factory.CreateUserClientAsync();
        var tooLate = (await LatestPriceDateAsync()).AddDays(-21);

        var response = await client.PostJsonAsync("/simulations", new { name = "x", startDate = tooLate.ToString("yyyy-MM-dd") });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task At_most_five_simulations_per_user()
    {
        var client = await _factory.CreateUserClientAsync();
        for (var i = 0; i < 5; i++)
            await CreateAsync(client, "2010-01-04", $"Run {i}");

        var sixth = await client.PostJsonAsync("/simulations", new { name = "One too many", startDate = "2010-01-04" });

        Assert.Equal(HttpStatusCode.BadRequest, sixth.StatusCode);
        Assert.Equal(5, (await (await client.GetAsync("/simulations")).ReadAsync<List<SimulationSummaryDto>>()).Count);
    }

    [Fact]
    public async Task Advance_moves_by_price_weeks_and_clamps_at_the_end()
    {
        var client = await _factory.CreateUserClientAsync();
        var latest = await LatestPriceDateAsync();
        var sim = await CreateAsync(client, latest.AddDays(-35).ToString("yyyy-MM-dd")); // 5 weeks before the end

        var oneWeek = await (await client.PostJsonAsync($"/simulations/{sim.Id}/advance", new { weeks = 1 })).ReadAsync<SimulationDto>();
        Assert.Equal(sim.CurrentDate.AddDays(7), oneWeek.CurrentDate);

        var toEnd = await (await client.PostJsonAsync($"/simulations/{sim.Id}/advance", new { weeks = 52 })).ReadAsync<SimulationDto>();
        Assert.Equal(latest, toEnd.CurrentDate);
        Assert.True(toEnd.IsFinished);
        Assert.Equal(latest, toEnd.LatestAvailableDate);

        var beyond = await client.PostJsonAsync($"/simulations/{sim.Id}/advance", new { weeks = 1 });
        Assert.Equal(HttpStatusCode.BadRequest, beyond.StatusCode);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(53)]
    public async Task Advance_accepts_1_to_52_weeks(int weeks)
    {
        var client = await _factory.CreateUserClientAsync();
        var sim = await CreateAsync(client, "2010-01-04");

        var response = await client.PostJsonAsync($"/simulations/{sim.Id}/advance", new { weeks });

        Assert.Equal(["Advance between 1 and 52 weeks."], await response.ValidationErrorsAsync("weeks"));
    }

    [Fact]
    public async Task List_shows_value_and_return_at_each_current_date()
    {
        var client = await _factory.CreateUserClientAsync();
        var sim = await CreateAsync(client, "2009-03-02");
        await client.PostJsonAsync($"/simulations/{sim.Id}/trades", new { symbol = "SPY", side = "Buy", amount = 5000 });
        await client.PostJsonAsync($"/simulations/{sim.Id}/advance", new { weeks = 52 });

        var list = await (await client.GetAsync("/simulations")).ReadAsync<List<SimulationSummaryDto>>();
        var row = Assert.Single(list);
        var detail = await (await client.GetAsync($"/simulations/{sim.Id}")).ReadAsync<SimulationDto>();

        Assert.Equal(detail.CurrentDate, row.CurrentDate);
        Assert.Equal(detail.Portfolio.TotalValue, row.TotalValue);
        Assert.True(row.TotalReturn > 0); // March 2009 was the bottom: a year later SPY was far higher
    }

    [Fact]
    public async Task Delete_removes_the_simulation_and_its_trades()
    {
        var client = await _factory.CreateUserClientAsync();
        var sim = await CreateAsync(client, "2010-01-04");
        await client.PostJsonAsync($"/simulations/{sim.Id}/trades", new { symbol = "AGG", side = "Buy", quantity = 1 });

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/simulations/{sim.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/simulations/{sim.Id}")).StatusCode);
        await _factory.WithDbAsync(async db => Assert.False(await db.Trades.AnyAsync(t => t.PortfolioId == sim.Id)));
    }

    [Fact]
    public async Task Other_users_simulations_are_not_found()
    {
        var owner = await _factory.CreateUserClientAsync();
        var stranger = await _factory.CreateUserClientAsync();
        var sim = await CreateAsync(owner, "2010-01-04");

        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync($"/simulations/{sim.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync($"/simulations/{sim.Id}/market")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync($"/simulations/{sim.Id}/trades")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.PostJsonAsync($"/simulations/{sim.Id}/trades", new { symbol = "SPY", side = "Buy", quantity = 1 })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.PostJsonAsync($"/simulations/{sim.Id}/advance", new { weeks = 1 })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.DeleteAsync($"/simulations/{sim.Id}")).StatusCode);
    }

    [Fact]
    public async Task The_live_portfolio_is_not_a_simulation_and_simulations_do_not_touch_it()
    {
        var client = await _factory.CreateUserClientAsync();
        var live = await (await client.GetAsync("/portfolio")).ReadAsync<PortfolioDto>();
        var sim = await CreateAsync(client, "2010-01-04");
        await client.PostJsonAsync($"/simulations/{sim.Id}/trades", new { symbol = "SPY", side = "Buy", quantity = 1 });

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/simulations/{live.Id}")).StatusCode);
        var liveAfter = await (await client.GetAsync("/portfolio")).ReadAsync<PortfolioDto>();
        Assert.Equal(10000m, liveAfter.Cash);
        Assert.Empty(liveAfter.Holdings);
    }
}
