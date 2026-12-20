using Microsoft.EntityFrameworkCore;
using PaperTrade.Api.Data;
using PaperTrade.Api.Dto;
using PaperTrade.Api.Models;

namespace PaperTrade.Api.Services.Prices
{
    public interface IPriceAdminService
    {
        Task<IReadOnlyList<PriceStatusDto>> GetStatusAsync(CancellationToken ct = default);
        Task<PriceRefreshResultDto> RefreshAsync(CancellationToken ct = default);
    }

    /// <summary>Price status per ETF and the admin refresh: downloads each ETF and appends weeks newer than stored.</summary>
    public class PriceAdminService : IPriceAdminService
    {
        private readonly PaperTradeDbContext _db;
        private readonly IPriceDownloader _downloader;
        private readonly ILogger<PriceAdminService> _logger;
        private readonly TimeProvider _time;
        private readonly TimeSpan _delayBetweenSymbols;

        public PriceAdminService(
            PaperTradeDbContext db,
            IPriceDownloader downloader,
            ILogger<PriceAdminService> logger,
            TimeProvider time,
            IConfiguration configuration)
        {
            _db = db;
            _downloader = downloader;
            _logger = logger;
            _time = time;
            // Pause between symbols to be polite to Yahoo (0 in tests)
            _delayBetweenSymbols = TimeSpan.FromSeconds(configuration.GetValue("PriceRefresh:DelaySeconds", 1.0));
        }

        public async Task<IReadOnlyList<PriceStatusDto>> GetStatusAsync(CancellationToken ct = default)
        {
            var stats = await _db.EtfPrices
                .GroupBy(p => p.EtfId)
                .Select(g => new { EtfId = g.Key, First = g.Min(p => p.Date), Latest = g.Max(p => p.Date), Count = g.Count() })
                .ToDictionaryAsync(s => s.EtfId, ct);
            var etfs = await _db.Etfs.AsNoTracking().OrderBy(e => e.Symbol).ToListAsync(ct);

            return etfs.Select(e => stats.TryGetValue(e.Id, out var s)
                    ? new PriceStatusDto(e.Symbol, e.Name, s.First, s.Latest, s.Count)
                    : new PriceStatusDto(e.Symbol, e.Name, null, null, 0))
                .ToList();
        }

        public async Task<PriceRefreshResultDto> RefreshAsync(CancellationToken ct = default)
        {
            var today = DateOnly.FromDateTime(_time.GetUtcNow().UtcDateTime);
            var etfs = await _db.Etfs.AsNoTracking().OrderBy(e => e.Symbol).ToListAsync(ct);
            var latestByEtf = await _db.EtfPrices
                .GroupBy(p => p.EtfId)
                .Select(g => new { EtfId = g.Key, Latest = g.Max(p => p.Date) })
                .ToDictionaryAsync(x => x.EtfId, x => x.Latest, ct);

            var items = new List<PriceRefreshItemDto>();
            for (var i = 0; i < etfs.Count; i++)
            {
                var etf = etfs[i];
                if (i > 0 && _delayBetweenSymbols > TimeSpan.Zero)
                    await Task.Delay(_delayBetweenSymbols, _time, ct);

                DateOnly? latest = latestByEtf.TryGetValue(etf.Id, out var l) ? l : null;
                var rows = await _downloader.DownloadAsync(etf.Symbol, today, ct);
                if (rows == null)
                {
                    items.Add(new PriceRefreshItemDto(etf.Symbol, 0, latest, "Download failed."));
                    continue;
                }

                // Append only: weeks already stored are never rewritten
                var newRows = rows.Where(r => latest == null || r.Date > latest).ToList();
                _db.EtfPrices.AddRange(newRows.Select(r => new EtfPrice { EtfId = etf.Id, Date = r.Date, Close = r.Close }));
                await _db.SaveChangesAsync(ct);
                _db.ChangeTracker.Clear();

                var newLatest = newRows.Count > 0 ? newRows[^1].Date : latest;
                items.Add(new PriceRefreshItemDto(etf.Symbol, newRows.Count, newLatest, null));
            }

            var total = items.Sum(i => i.Added);
            _logger.LogInformation("Price refresh added {Total} weeks ({Failed} failed).", total, items.Count(i => i.Error != null));
            return new PriceRefreshResultDto(total, items);
        }
    }
}
