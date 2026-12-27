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
        private readonly TimeProvider _time;

        public YahooPriceDownloader(HttpClient http, ILogger<YahooPriceDownloader> logger, TimeProvider time)
        {
            _time = time;
            _downloader = new YahooDownloader(http, message => logger.LogInformation("{Message}", message.Trim()));
        }

        public async Task<IReadOnlyList<PricePointDto>?> DownloadAsync(string symbol, DateOnly today, CancellationToken ct = default)
        {
            var result = await _downloader.DownloadAsync(symbol, today);
            return result?.Rows.Select(r => new PricePointDto(r.Date, r.Close)).ToList();
        }

        public async Task<DailyDownload?> DownloadDailyAsync(string symbol, DateOnly from, CancellationToken ct = default)
        {
            var result = await _downloader.DownloadDailyAsync(symbol, from, _time.GetUtcNow());
            return result == null ? null : new DailyDownload(
                result.Rows.Select(r => new PricePointDto(r.Date, r.Close)).ToList(),
                (result.Dividends ?? []).Select(d => new DividendPoint(d.ExDate, d.Amount)).ToList());
        }
    }
}
