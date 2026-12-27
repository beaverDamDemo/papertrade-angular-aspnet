using PaperTrade.Api.Dto;

namespace PaperTrade.Api.Services.Prices
{
    /// <summary>Downloads weekly and daily closes for one ETF (Yahoo in production, a fake in tests).</summary>
    public interface IPriceDownloader
    {
        /// <summary>Weeks in ascending order, or null when the download failed.</summary>
        Task<IReadOnlyList<PricePointDto>?> DownloadAsync(string symbol, DateOnly today, CancellationToken ct = default);

        /// <summary>
        /// Real closes of finished trading days since <paramref name="from"/> in ascending order, or null when the
        /// download failed.
        /// </summary>
        Task<IReadOnlyList<PricePointDto>?> DownloadDailyAsync(string symbol, DateOnly from, CancellationToken ct = default);
    }
}
