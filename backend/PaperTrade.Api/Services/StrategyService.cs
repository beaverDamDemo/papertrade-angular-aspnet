using Microsoft.EntityFrameworkCore;
using PaperTrade.Api.Data;
using PaperTrade.Api.Dto;

namespace PaperTrade.Api.Services
{
    /// <summary>Loads the price series a backtest needs and hands them to the pure BacktestEngine.</summary>
    public interface IStrategyService
    {
        Task<BacktestOutcome> BacktestAsync(BacktestRequestDto request, CancellationToken ct = default);
    }

    public class StrategyService : IStrategyService
    {
        private readonly PaperTradeDbContext _db;

        public StrategyService(PaperTradeDbContext db) => _db = db;

        public async Task<BacktestOutcome> BacktestAsync(BacktestRequestDto request, CancellationToken ct = default)
        {
            var symbols = request.Scenarios
                .SelectMany(s => s.Allocation)
                .Select(a => a.Symbol.Trim().ToUpperInvariant())
                .Distinct()
                .ToList();
            var start = request.StartDate!.Value;
            var end = request.EndDate!.Value;

            // Unknown symbols stay out of the dictionary; the engine reports them
            var rows = await _db.EtfPrices
                .AsNoTracking()
                .Where(p => symbols.Contains(p.Etf!.Symbol) && p.Date >= start && p.Date <= end)
                .OrderBy(p => p.Date)
                .Select(p => new { p.Etf!.Symbol, p.Date, p.Close })
                .ToListAsync(ct);
            var known = await _db.Etfs.Where(e => symbols.Contains(e.Symbol)).Select(e => e.Symbol).ToListAsync(ct);

            var prices = known.ToDictionary(
                symbol => symbol,
                symbol => (IReadOnlyList<PricePointDto>)rows.Where(r => r.Symbol == symbol).Select(r => new PricePointDto(r.Date, r.Close)).ToList());
            return BacktestEngine.Run(request, prices);
        }
    }
}
