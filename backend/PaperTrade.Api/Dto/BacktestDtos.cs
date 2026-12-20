using System.ComponentModel.DataAnnotations;

namespace PaperTrade.Api.Dto
{
    public enum RebalanceFrequency
    {
        None,
        Quarterly,
        Yearly
    }

    public record BacktestRequestDto
    {
        /// <summary>Snapped to the first price week on or after this date.</summary>
        [Required(ErrorMessage = "Choose a start date.")]
        public DateOnly? StartDate { get; init; }

        /// <summary>Snapped to the last price week on or before this date.</summary>
        [Required(ErrorMessage = "Choose an end date.")]
        public DateOnly? EndDate { get; init; }

        [Required(ErrorMessage = "Add at least one scenario.")]
        [MinLength(1, ErrorMessage = "Add at least one scenario.")]
        [MaxLength(4, ErrorMessage = "Compare at most 4 scenarios.")]
        public List<BacktestScenarioDto> Scenarios { get; init; } = [];
    }

    public record BacktestScenarioDto
    {
        [Required(ErrorMessage = "Give the scenario a name.")]
        [StringLength(60, MinimumLength = 1, ErrorMessage = "Name can be at most 60 characters.")]
        public string Name { get; init; } = string.Empty;

        [Range(0, 1_000_000_000, ErrorMessage = "Initial amount must be between 0 and 1,000,000,000.")]
        public decimal InitialAmount { get; init; }

        [Range(0, 10_000_000, ErrorMessage = "Monthly contribution must be between 0 and 10,000,000.")]
        public decimal MonthlyContribution { get; init; }

        [Required(ErrorMessage = "Add at least one ETF.")]
        [MinLength(1, ErrorMessage = "Add at least one ETF.")]
        [MaxLength(17, ErrorMessage = "Use at most 17 ETFs.")]
        public List<AllocationDto> Allocation { get; init; } = [];

        public RebalanceFrequency Rebalance { get; init; } = RebalanceFrequency.None;

        [Range(0, 50, ErrorMessage = "Fee per trade must be between 0 and 50.")]
        public decimal FeePerTrade { get; init; }

        /// <summary>Fund expense ratio in percent per year, e.g. 0.1 for 0.1%.</summary>
        [Range(0, 3, ErrorMessage = "Annual fund fee must be between 0% and 3%.")]
        public decimal AnnualFeePercent { get; init; }
    }

    public record AllocationDto
    {
        [Required(ErrorMessage = "Choose an ETF.")]
        public string Symbol { get; init; } = string.Empty;

        /// <summary>Target weight as a fraction: 0.6 for 60%.</summary>
        [Range(typeof(decimal), "0.0001", "1", ErrorMessage = "Weight must be above 0% and at most 100%.")]
        public decimal Weight { get; init; }
    }

    public record BacktestResultDto(DateOnly StartDate, DateOnly EndDate, IReadOnlyList<ScenarioResultDto> Scenarios);

    public record ScenarioResultDto(string Name, IReadOnlyList<BacktestPointDto> Series, BacktestSummaryDto Summary);

    /// <summary>One week: portfolio value and the money put in so far (initial + contributions).</summary>
    public record BacktestPointDto(DateOnly Date, decimal Value, decimal Invested);

    /// <summary>
    /// TotalReturn = final / invested − 1. Cagr and MaxDrawdown come from the time-weighted index (contributions
    /// excluded); MaxDrawdown is the largest peak-to-trough fall as a negative fraction (−0.5 = −50%).
    /// </summary>
    public record BacktestSummaryDto(
        decimal FinalValue,
        decimal TotalInvested,
        decimal TotalReturn,
        decimal? Cagr,
        decimal MaxDrawdown,
        decimal TotalTradeFees,
        decimal TotalFundFees,
        int TradeCount);
}
