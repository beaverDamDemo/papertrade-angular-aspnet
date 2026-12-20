using PaperTrade.Api.Dto;

namespace PaperTrade.Api.Services.Prices
{
    /// <summary>Downloads complete weekly adjusted closes for one ETF (Yahoo in production, a fake in tests).</summary>
    public interface IPriceDownloader
    {
        /// <summary>Weeks in ascending order, or null when the download failed.</summary>
        Task<IReadOnlyList<PricePointDto>?> DownloadAsync(string symbol, DateOnly today, CancellationToken ct = default);
    }
}
