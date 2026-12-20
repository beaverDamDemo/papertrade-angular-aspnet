using PaperTrade.Api.Dto;
using PaperTrade.Api.Services;

namespace PaperTrade.Api.Tests.Strategies;

/// <summary>BacktestEngine on tiny, clearly fake series (TEST1/TEST2) whose answers can be checked by hand.</summary>
public class BacktestEngineTests
{
    private static readonly DateOnly Jan6 = new(2020, 1, 6);

    /// <summary>Weekly closes starting at <paramref name="start"/>.</summary>
    private static List<PricePointDto> Weekly(DateOnly start, params decimal[] closes) =>
        closes.Select((close, i) => new PricePointDto(start.AddDays(7 * i), close)).ToList();

    private static Dictionary<string, IReadOnlyList<PricePointDto>> Prices(params (string Symbol, List<PricePointDto> Series)[] series) =>
        series.ToDictionary(s => s.Symbol, s => (IReadOnlyList<PricePointDto>)s.Series);

    private static BacktestScenarioDto Scenario(
        decimal initial = 10000,
        decimal monthly = 0,
        RebalanceFrequency rebalance = RebalanceFrequency.None,
        decimal fee = 0,
        decimal annualFee = 0,
        params (string Symbol, decimal Weight)[] allocation) => new()
    {
        Name = "Test",
        InitialAmount = initial,
        MonthlyContribution = monthly,
        Rebalance = rebalance,
        FeePerTrade = fee,
        AnnualFeePercent = annualFee,
        Allocation = (allocation.Length == 0 ? [("TEST1", 1m)] : allocation)
            .Select(a => new AllocationDto { Symbol = a.Symbol, Weight = a.Weight }).ToList()
    };

    private static BacktestRequestDto Request(DateOnly start, DateOnly end, params BacktestScenarioDto[] scenarios) =>
        new() { StartDate = start, EndDate = end, Scenarios = scenarios.ToList() };

    private static ScenarioResultDto RunOne(Dictionary<string, IReadOnlyList<PricePointDto>> prices, BacktestScenarioDto scenario, DateOnly? start = null, DateOnly? end = null)
    {
        var outcome = BacktestEngine.Run(Request(start ?? new DateOnly(2000, 1, 1), end ?? new DateOnly(2030, 1, 1), scenario), prices);
        Assert.True(outcome.IsValid, string.Join("; ", outcome.Errors.SelectMany(e => e.Value)));
        return Assert.Single(outcome.Result!.Scenarios);
    }

    [Fact]
    public void Lump_sum_follows_the_price()
    {
        var result = RunOne(Prices(("TEST1", Weekly(Jan6, 100, 110, 99))), Scenario());

        Assert.Equal([10000m, 11000m, 9900m], result.Series.Select(p => p.Value));
        Assert.All(result.Series, p => Assert.Equal(10000m, p.Invested));
        Assert.Equal(9900m, result.Summary.FinalValue);
        Assert.Equal(-0.01m, result.Summary.TotalReturn);
        Assert.Equal(-0.1m, result.Summary.MaxDrawdown); // 11000 → 9900
        Assert.Equal(1, result.Summary.TradeCount);
    }

    [Fact]
    public void Dates_snap_to_price_weeks()
    {
        var outcome = BacktestEngine.Run(
            Request(new DateOnly(2020, 1, 2), new DateOnly(2020, 1, 25), Scenario()),
            Prices(("TEST1", Weekly(Jan6, 100, 100, 100, 100))));

        Assert.Equal(Jan6, outcome.Result!.StartDate);
        Assert.Equal(new DateOnly(2020, 1, 20), outcome.Result.EndDate);
        Assert.Equal(3, outcome.Result.Scenarios[0].Series.Count);
    }

    [Fact]
    public void Split_without_rebalancing_lets_weights_drift()
    {
        var result = RunOne(
            Prices(("TEST1", Weekly(Jan6, 100, 200)), ("TEST2", Weekly(Jan6, 100, 100))),
            Scenario(allocation: [("TEST1", 0.5m), ("TEST2", 0.5m)]));

        Assert.Equal(15000m, result.Summary.FinalValue); // 50 × 200 + 50 × 100
        Assert.Equal(2, result.Summary.TradeCount);
    }

    [Fact]
    public void Trade_fees_reduce_what_gets_invested()
    {
        var result = RunOne(
            Prices(("TEST1", Weekly(Jan6, 100, 100)), ("TEST2", Weekly(Jan6, 100, 100))),
            Scenario(initial: 1002, fee: 1, allocation: [("TEST1", 0.5m), ("TEST2", 0.5m)]));

        Assert.Equal(1000m, result.Summary.FinalValue); // 1002 − 2 fees
        Assert.Equal(2m, result.Summary.TotalTradeFees);
        Assert.Equal(1002m, result.Summary.TotalInvested);
    }

    [Fact]
    public void Yearly_rebalance_restores_targets_on_the_first_week_of_the_year()
    {
        var dec21 = new DateOnly(2020, 12, 21);
        // TEST1 doubles, then the year turns (rebalance), then both fall back to 100
        var prices = Prices(("TEST1", Weekly(dec21, 100, 200, 200, 100)), ("TEST2", Weekly(dec21, 100, 100, 100, 100)));

        var rebalanced = RunOne(prices, Scenario(rebalance: RebalanceFrequency.Yearly, allocation: [("TEST1", 0.5m), ("TEST2", 0.5m)]));
        var drifting = RunOne(prices, Scenario(allocation: [("TEST1", 0.5m), ("TEST2", 0.5m)]));

        // 2021-01-04: 15000 split 7500/7500 → 37.5 TEST1 + 75 TEST2; at 100 each that is 11250
        Assert.Equal(11250m, rebalanced.Summary.FinalValue);
        Assert.Equal(4, rebalanced.Summary.TradeCount); // 2 initial buys + 1 sell + 1 buy
        Assert.Equal(10000m, drifting.Summary.FinalValue);
    }

    [Fact]
    public void Quarterly_rebalance_happens_at_a_quarter_start_but_yearly_does_not()
    {
        var mar23 = new DateOnly(2020, 3, 23);
        var prices = Prices(("TEST1", Weekly(mar23, 100, 200, 200, 100)), ("TEST2", Weekly(mar23, 100, 100, 100, 100)));

        var quarterly = RunOne(prices, Scenario(rebalance: RebalanceFrequency.Quarterly, allocation: [("TEST1", 0.5m), ("TEST2", 0.5m)]));
        var yearly = RunOne(prices, Scenario(rebalance: RebalanceFrequency.Yearly, allocation: [("TEST1", 0.5m), ("TEST2", 0.5m)]));

        Assert.Equal(11250m, quarterly.Summary.FinalValue); // rebalanced on 2020-04-06
        Assert.Equal(10000m, yearly.Summary.FinalValue);
    }

    [Fact]
    public void Rebalancing_with_fees_pays_them_from_the_sale()
    {
        var dec21 = new DateOnly(2020, 12, 21);
        var prices = Prices(("TEST1", Weekly(dec21, 100, 200, 200)), ("TEST2", Weekly(dec21, 100, 100, 100)));

        var result = RunOne(prices, Scenario(initial: 10002, fee: 1, rebalance: RebalanceFrequency.Yearly, allocation: [("TEST1", 0.5m), ("TEST2", 0.5m)]));

        // 15000 before; the sell and the buy cost $1 each
        Assert.Equal(14998m, result.Summary.FinalValue);
        Assert.Equal(4m, result.Summary.TotalTradeFees);
        Assert.Equal(4, result.Summary.TradeCount);
    }

    [Fact]
    public void Monthly_contributions_go_in_on_the_first_price_week_of_each_month()
    {
        // Jan 6, 13, 20, 27, Feb 3
        var result = RunOne(Prices(("TEST1", Weekly(Jan6, 100, 100, 100, 100, 100))), Scenario(initial: 0, monthly: 100));

        Assert.Equal([100m, 100m, 100m, 100m, 200m], result.Series.Select(p => p.Invested));
        Assert.Equal(200m, result.Summary.FinalValue);
        Assert.Equal(2, result.Summary.TradeCount);
        Assert.Equal(0m, result.Summary.TotalReturn);
        Assert.Equal(0m, result.Summary.Cagr);
    }

    [Fact]
    public void Mixed_plan_measures_returns_without_the_new_money()
    {
        // 1000 + January's 100 at 100 (11 shares); price halves; Feb 3 adds 100 at 50 (2 shares) → 13 × 50 = 650
        var result = RunOne(Prices(("TEST1", Weekly(Jan6, 100, 100, 100, 100, 50))), Scenario(initial: 1000, monthly: 100));

        Assert.Equal(650m, result.Summary.FinalValue);
        Assert.Equal(1200m, result.Summary.TotalInvested); // 1000 + January 100 + February 100
        Assert.Equal(-0.5m, result.Summary.MaxDrawdown); // the time-weighted index halves; contributions do not hide it
        Assert.Equal(Math.Round(650m / 1200m - 1, 6), result.Summary.TotalReturn);
    }

    [Fact]
    public void Fund_fees_are_taken_weekly_from_the_holdings()
    {
        // 2.6% a year = 0.05% a week
        var result = RunOne(Prices(("TEST1", Weekly(Jan6, 100, 100, 100))), Scenario(annualFee: 2.6m));

        // 10000 → 9995 → 9990.0025
        Assert.Equal([10000m, 9995m, 9990m], result.Series.Select(p => p.Value));
        Assert.Equal(10m, result.Summary.TotalFundFees); // 5 + 4.9975
    }

    [Fact]
    public void Cagr_and_drawdown_on_a_four_year_series()
    {
        var prices = Prices(("TEST1", [
            new PricePointDto(new DateOnly(2020, 1, 1), 100),
            new PricePointDto(new DateOnly(2022, 1, 1), 50),
            new PricePointDto(new DateOnly(2024, 1, 1), 200)
        ]));

        var result = RunOne(prices, Scenario());

        Assert.Equal(0.189207m, result.Summary.Cagr); // 2^(1/4) − 1 over 1461 days = 4 years
        Assert.Equal(-0.5m, result.Summary.MaxDrawdown);
        Assert.Equal(1m, result.Summary.TotalReturn);
    }

    [Fact]
    public void Scenarios_run_independently_on_the_same_period()
    {
        var prices = Prices(("TEST1", Weekly(Jan6, 100, 110)), ("TEST2", Weekly(Jan6, 100, 90)));
        var outcome = BacktestEngine.Run(
            Request(Jan6, Jan6.AddDays(7), Scenario(allocation: [("TEST1", 1m)]) with { Name = "A" }, Scenario(allocation: [("TEST2", 1m)]) with { Name = "B" }),
            prices);

        Assert.Equal(["A", "B"], outcome.Result!.Scenarios.Select(s => s.Name));
        Assert.Equal([11000m, 9000m], outcome.Result.Scenarios.Select(s => s.Summary.FinalValue));
    }

    [Fact]
    public void Validation_reports_every_problem_with_its_scenario()
    {
        var prices = Prices(("TEST1", Weekly(Jan6, 100, 100, 100)), ("TEST2", Weekly(Jan6.AddDays(7), 100, 100)));
        var outcome = BacktestEngine.Run(
            Request(Jan6, Jan6.AddDays(14),
                Scenario(allocation: [("TEST1", 0.5m), ("TEST1", 0.4m)]),
                Scenario(initial: 0, monthly: 0, allocation: [("NOPE", 0.5m), ("TEST2", 0.5m)])),
            prices);

        Assert.False(outcome.IsValid);
        Assert.Equal(["Weights must add up to 100%.", "TEST1 is listed more than once."], outcome.Errors["Scenarios[0].Allocation"]);
        Assert.Equal(["Enter an initial amount or a monthly contribution."], outcome.Errors["Scenarios[1].InitialAmount"]);
        Assert.Equal(["Unknown ETF: NOPE.", "TEST2 has no price for the start week (2020-01-06)."], outcome.Errors["Scenarios[1].Allocation"]);
    }

    [Fact]
    public void Weights_within_the_tolerance_are_accepted()
    {
        var prices = Prices(("TEST1", Weekly(Jan6, 100, 100)), ("TEST2", Weekly(Jan6, 100, 100)));

        var outcome = BacktestEngine.Run(Request(Jan6, Jan6.AddDays(7), Scenario(allocation: [("test1", 0.3333m), ("TEST2", 0.6667m)])), prices);

        Assert.True(outcome.IsValid);
    }

    [Fact]
    public void End_must_come_after_start_with_at_least_two_price_weeks()
    {
        var prices = Prices(("TEST1", Weekly(Jan6, 100, 100)));

        Assert.Equal(["End date must be after the start date."], BacktestEngine.Run(Request(Jan6, Jan6, Scenario()), prices).Errors["EndDate"]);
        Assert.Equal(["There are fewer than two price weeks in this period."],
            BacktestEngine.Run(Request(Jan6, Jan6.AddDays(3), Scenario()), prices).Errors["StartDate"]);
    }
}
