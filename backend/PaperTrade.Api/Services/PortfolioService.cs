using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using PaperTrade.Api.Data;
using PaperTrade.Api.Models;
using PaperTrade.Api.Options;

namespace PaperTrade.Api.Services
{
    public interface IPortfolioService
    {
        /// <summary>
        /// The user's Live portfolio (untracked), created on first access for users that have none yet,
        /// e.g. the seeded admin.
        /// </summary>
        Task<Portfolio> GetOrCreateLiveAsync(int userId, CancellationToken ct = default);
    }

    public class PortfolioService : IPortfolioService
    {
        private readonly PaperTradeDbContext _db;
        private readonly TradingSettings _settings;

        public PortfolioService(PaperTradeDbContext db, IOptions<TradingSettings> settings)
        {
            _db = db;
            _settings = settings.Value;
        }

        public async Task<Portfolio> GetOrCreateLiveAsync(int userId, CancellationToken ct = default)
        {
            // Lowest id wins should two first requests ever race and both create one
            var live = await _db.Portfolios.AsNoTracking()
                .Where(p => p.UserId == userId && p.Kind == PortfolioKind.Live)
                .OrderBy(p => p.Id)
                .FirstOrDefaultAsync(ct);
            if (live != null)
                return live;

            live = Portfolio.CreateLive(_settings.StartingCash);
            live.UserId = userId;
            _db.Portfolios.Add(live);
            await _db.SaveChangesAsync(ct);
            _db.Entry(live).State = EntityState.Detached;
            return live;
        }
    }
}
