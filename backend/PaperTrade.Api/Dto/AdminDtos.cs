namespace PaperTrade.Api.Dto
{
    public record AdminUserDto(int Id, string Email, string Username, string Role, DateTime CreatedAt);

    /// <summary>What is stored for one ETF: first and latest price week and the number of weeks.</summary>
    public record PriceStatusDto(string Symbol, string Name, DateOnly? FirstDate, DateOnly? LatestDate, int Count);

    /// <summary>Per ETF: weeks added by a refresh, the latest week afterwards, or why it failed.</summary>
    public record PriceRefreshItemDto(string Symbol, int Added, DateOnly? LatestDate, string? Error);

    public record PriceRefreshResultDto(int TotalAdded, IReadOnlyList<PriceRefreshItemDto> Items);
}
