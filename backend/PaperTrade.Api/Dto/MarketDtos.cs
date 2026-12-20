using PaperTrade.Api.Models;

namespace PaperTrade.Api.Dto
{
    /// <summary>
    /// One row of the market list. Changes and returns are fractions (0.05 = +5 %), null when the history is
    /// too short.
    /// </summary>
    public record EtfSummaryDto(
        string Symbol,
        string Name,
        AssetClass AssetClass,
        string Region,
        decimal LatestPrice,
        DateOnly LatestDate,
        decimal? Change1W,
        decimal? Change1Y);

    /// <summary>
    /// Summary plus history facts. Return3Y/5Y/10Y are annualized; Return1Y equals the 1-year change.
    /// </summary>
    public record EtfDetailDto(
        string Symbol,
        string Name,
        AssetClass AssetClass,
        string Region,
        decimal LatestPrice,
        DateOnly LatestDate,
        decimal? Change1W,
        decimal? Change1Y,
        DateOnly FirstPriceDate,
        decimal? Return1Y,
        decimal? Return3Y,
        decimal? Return5Y,
        decimal? Return10Y);

    /// <summary>A weekly adjusted close.</summary>
    public record PricePointDto(DateOnly Date, decimal Close);
}
