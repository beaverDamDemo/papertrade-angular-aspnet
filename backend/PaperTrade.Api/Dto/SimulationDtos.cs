using System.ComponentModel.DataAnnotations;

namespace PaperTrade.Api.Dto
{
    public record CreateSimulationDto
    {
        [Required(ErrorMessage = "Give the simulation a name.")]
        [StringLength(100, MinimumLength = 1, ErrorMessage = "Name can be at most 100 characters.")]
        public string Name { get; init; } = string.Empty;

        /// <summary>Snapped to the first price week on or after this date.</summary>
        [Required(ErrorMessage = "Choose a start date.")]
        public DateOnly? StartDate { get; init; }
    }

    public record AdvanceSimulationDto
    {
        [Range(1, 52, ErrorMessage = "Advance between 1 and 52 weeks.")]
        public int Weeks { get; init; }
    }

    /// <summary>One row of the simulation list, valued at its current date.</summary>
    public record SimulationSummaryDto(
        int Id,
        string Name,
        DateOnly StartDate,
        DateOnly CurrentDate,
        decimal TotalValue,
        decimal TotalReturn,
        bool IsFinished);

    /// <summary>
    /// A simulation: its portfolio valued at CurrentDate, the dates, and whether it has reached the latest price
    /// week (IsFinished: it cannot advance any more).
    /// </summary>
    public record SimulationDto(
        int Id,
        string Name,
        DateOnly StartDate,
        DateOnly CurrentDate,
        DateOnly LatestAvailableDate,
        bool IsFinished,
        PortfolioDto Portfolio);
}
