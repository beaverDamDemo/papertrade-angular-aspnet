namespace PaperTrade.Api.Dto
{
    public record AdminUserDto(int Id, string Email, string Username, string Role, DateTime CreatedAt);

    /// <summary>What is stored for one ETF: first and latest price week, the number of weeks, and the latest daily price.</summary>
    public record PriceStatusDto(string Symbol, string Name, DateOnly? FirstDate, DateOnly? LatestDate, int Count, DateOnly? LatestDay);

    /// <summary>Per ETF: weeks and days added by a refresh, the latest of each afterwards, and why it failed.</summary>
    public record PriceRefreshItemDto(
        string Symbol, int AddedWeeks, int AddedDays, DateOnly? LatestDate, DateOnly? LatestDay, string? Error);

    public record PriceRefreshResultDto(int AddedWeeks, int AddedDays, IReadOnlyList<PriceRefreshItemDto> Items);
}
