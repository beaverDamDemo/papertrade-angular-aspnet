using PaperTrade.Api.Dto;

namespace PaperTrade.Api.Services.Prices
{
    public record DividendPoint(DateOnly ExDate, decimal AmountPerShare);

    /// <summary>Daily closes and dividends of one ETF, both in ascending order.</summary>
    public record DailyDownload(IReadOnlyList<PricePointDto> Days, IReadOnlyList<DividendPoint> Dividends);

    /// <summary>Downloads weekly and daily closes for one ETF (Yahoo in production, a fake in tests).</summary>
    public interface IPriceDownloader
    {
        /// <summary>Weeks in ascending order, or null when the download failed.</summary>
        Task<IReadOnlyList<PricePointDto>?> DownloadAsync(string symbol, DateOnly today, CancellationToken ct = default);

        /// <summary>
        /// Real closes of finished trading days and the dividends since <paramref name="from"/>, or null when the
        /// download failed.
        /// </summary>
        Task<DailyDownload?> DownloadDailyAsync(string symbol, DateOnly from, CancellationToken ct = default);
    }
}
