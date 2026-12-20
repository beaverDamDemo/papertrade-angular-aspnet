using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using PaperTrade.Api.Data;
using PaperTrade.Api.Dto;
using PaperTrade.Api.Models;
using PaperTrade.Api.Options;

namespace PaperTrade.Api.Services
{
    /// <summary>
    /// Time-machine portfolios: a past start date that moves forward week by week. Everything shown for a
    /// simulation is valued at its CurrentDate, never later (see TradingService/MarketService asOf parameters).
    /// </summary>
    public interface ISimulationService
    {
        Task<IReadOnlyList<SimulationSummaryDto>> ListAsync(int userId, CancellationToken ct = default);
        Task<ServiceResult<SimulationDto>> CreateAsync(int userId, CreateSimulationDto request, CancellationToken ct = default);
        Task<SimulationDto?> GetAsync(int userId, int id, CancellationToken ct = default);
        Task<bool> DeleteAsync(int userId, int id, CancellationToken ct = default);
        Task<ServiceResult<SimulationDto>> AdvanceAsync(int userId, int id, int weeks, CancellationToken ct = default);

        /// <summary>The user's simulation (untracked), or null when it does not exist or belongs to someone else.</summary>
        Task<Portfolio?> FindAsync(int userId, int id, CancellationToken ct = default);
    }

    public class SimulationService : ISimulationService
    {
        /// <summary>Earliest allowed start: every ETF in the universe has prices from here on.</summary>
        public static readonly DateOnly EarliestStart = new(2006, 1, 2);

        /// <summary>A simulation must have at least this many weeks left to play.</summary>
        public const int MinWeeksToPlay = 4;

        private readonly PaperTradeDbContext _db;
        private readonly ITradingService _trading;
        private readonly TradingSettings _settings;

        public SimulationService(PaperTradeDbContext db, ITradingService trading, IOptions<TradingSettings> settings)
        {
            _db = db;
            _trading = trading;
            _settings = settings.Value;
        }

        public async Task<IReadOnlyList<SimulationSummaryDto>> ListAsync(int userId, CancellationToken ct = default)
        {
            var simulations = await Simulations(userId).OrderByDescending(p => p.CreatedAt).ToListAsync(ct);
            var latest = await LatestPriceDateAsync(ct);
            var result = new List<SimulationSummaryDto>(simulations.Count);
            foreach (var s in simulations)
            {
                var portfolio = await _trading.GetPortfolioAsync(s.Id, s.CurrentDate, ct);
                result.Add(new SimulationSummaryDto(s.Id, s.Name, s.StartDate!.Value, s.CurrentDate!.Value,
                    portfolio!.TotalValue, portfolio.TotalReturn, s.CurrentDate >= latest));
            }
            return result;
        }

        public async Task<ServiceResult<SimulationDto>> CreateAsync(int userId, CreateSimulationDto request, CancellationToken ct = default)
        {
            var name = request.Name.Trim();
            if (name.Length == 0)
                return ServiceError.Validation(nameof(CreateSimulationDto.Name), "Give the simulation a name.");

            if (await LatestPriceDateAsync(ct) is not DateOnly latest)
                return new ServiceError(StatusCodes.Status400BadRequest, "No price data is loaded yet.");

            var latestStart = latest.AddDays(-7 * MinWeeksToPlay);
            var requested = request.StartDate!.Value;
            if (requested < EarliestStart || requested > latestStart)
                return ServiceError.Validation(nameof(CreateSimulationDto.StartDate),
                    $"Start date must be between {EarliestStart:yyyy-MM-dd} and {latestStart:yyyy-MM-dd}.");

            if (await Simulations(userId).CountAsync(ct) >= _settings.MaxSimulationsPerUser)
                return new ServiceError(StatusCodes.Status400BadRequest,
                    $"You can keep at most {_settings.MaxSimulationsPerUser} simulations. Delete one to start another.");

            var start = await _db.EtfPrices.Where(p => p.Date >= requested).MinAsync(p => (DateOnly?)p.Date, ct);
            var simulation = new Portfolio
            {
                UserId = userId,
                Kind = PortfolioKind.TimeMachine,
                Name = name,
                Cash = _settings.StartingCash,
                StartingCash = _settings.StartingCash,
                StartDate = start,
                CurrentDate = start,
                CreatedAt = DateTime.UtcNow
            };
            _db.Portfolios.Add(simulation);
            await _db.SaveChangesAsync(ct);
            _db.ChangeTracker.Clear();

            return (await GetAsync(userId, simulation.Id, ct))!;
        }

        public async Task<SimulationDto?> GetAsync(int userId, int id, CancellationToken ct = default)
        {
            var simulation = await FindAsync(userId, id, ct);
            if (simulation == null)
                return null;

            var latest = await LatestPriceDateAsync(ct) ?? simulation.CurrentDate!.Value;
            var portfolio = await _trading.GetPortfolioAsync(id, simulation.CurrentDate, ct);
            return new SimulationDto(simulation.Id, simulation.Name, simulation.StartDate!.Value, simulation.CurrentDate!.Value,
                latest, simulation.CurrentDate >= latest, portfolio!);
        }

        public async Task<bool> DeleteAsync(int userId, int id, CancellationToken ct = default)
        {
            // Load the graph so the in-memory provider deletes holdings and trades too
            var simulation = await Simulations(userId, tracked: true)
                .Include(p => p.Holdings)
                .Include(p => p.Trades)
                .SingleOrDefaultAsync(p => p.Id == id, ct);
            if (simulation == null)
                return false;

            _db.Portfolios.Remove(simulation);
            await _db.SaveChangesAsync(ct);
            return true;
        }

        public async Task<ServiceResult<SimulationDto>> AdvanceAsync(int userId, int id, int weeks, CancellationToken ct = default)
        {
            var simulation = await Simulations(userId, tracked: true).SingleOrDefaultAsync(p => p.Id == id, ct);
            if (simulation == null)
                return ServiceError.NotFound("Simulation not found.");

            var current = simulation.CurrentDate!.Value;
            var upcoming = await _db.EtfPrices
                .Where(p => p.Date > current)
                .Select(p => p.Date)
                .Distinct()
                .OrderBy(d => d)
                .Take(weeks)
                .ToListAsync(ct);
            if (upcoming.Count == 0)
                return new ServiceError(StatusCodes.Status400BadRequest, "The simulation has reached the latest prices and cannot advance.");

            simulation.CurrentDate = upcoming[^1]; // clamps at the latest week when fewer remain
            simulation.Version = Guid.NewGuid();
            try
            {
                await _db.SaveChangesAsync(ct);
            }
            catch (DbUpdateConcurrencyException)
            {
                return ServiceError.Conflict("Simulation changed, please retry.");
            }
            _db.ChangeTracker.Clear();

            return (await GetAsync(userId, id, ct))!;
        }

        public Task<Portfolio?> FindAsync(int userId, int id, CancellationToken ct = default) =>
            Simulations(userId).SingleOrDefaultAsync(p => p.Id == id, ct);

        private IQueryable<Portfolio> Simulations(int userId, bool tracked = false)
        {
            var query = _db.Portfolios.Where(p => p.UserId == userId && p.Kind == PortfolioKind.TimeMachine);
            return tracked ? query : query.AsNoTracking();
        }

        private Task<DateOnly?> LatestPriceDateAsync(CancellationToken ct) =>
            _db.EtfPrices.MaxAsync(p => (DateOnly?)p.Date, ct);
    }
}
