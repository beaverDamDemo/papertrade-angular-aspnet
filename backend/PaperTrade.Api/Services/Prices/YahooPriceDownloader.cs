using PaperTrade.Api.Dto;
using PaperTrade.PriceImporter;

namespace PaperTrade.Api.Services.Prices
{
    /// <summary>
    /// The importer's YahooDownloader (compiled into this project as a linked file, see the csproj), so the admin
    /// refresh and the seed CSVs use exactly the same download and week-snapping rules.
    /// </summary>
    public class YahooPriceDownloader : IPriceDownloader
    {
        private readonly YahooDownloader _downloader;

        public YahooPriceDownloader(HttpClient http, ILogger<YahooPriceDownloader> logger)
        {
            _downloader = new YahooDownloader(http, message => logger.LogInformation("{Message}", message.Trim()));
        }

        public async Task<IReadOnlyList<PricePointDto>?> DownloadAsync(string symbol, DateOnly today, CancellationToken ct = default)
        {
            var result = await _downloader.DownloadAsync(symbol, today);
            return result?.Rows.Select(r => new PricePointDto(r.Date, r.Close)).ToList();
        }
    }
}
