using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PaperTrade.Api.Dto;
using PaperTrade.Api.Extensions;
using PaperTrade.Api.Models;
using PaperTrade.Api.Services;

namespace PaperTrade.Api.Controllers
{
    /// <summary>
    /// Time machine. Every read is cut off at the simulation's current date so the future never leaks:
    /// market, prices, valuation, trades and history.
    /// </summary>
    [ApiController]
    [Route("simulations")]
    [Authorize]
    public class SimulationsController : ApiControllerBase
    {
        private readonly ISimulationService _simulations;
        private readonly ITradingService _trading;
        private readonly IMarketService _market;

        public SimulationsController(ISimulationService simulations, ITradingService trading, IMarketService market)
        {
            _simulations = simulations;
            _trading = trading;
            _market = market;
        }

        [HttpGet]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<ActionResult<IReadOnlyList<SimulationSummaryDto>>> List(CancellationToken ct)
        {
            if (User.GetUserId() is not int userId)
                return Unauthorized();
            return Ok(await _simulations.ListAsync(userId, ct));
        }

        [HttpPost]
        [ProducesResponseType(StatusCodes.Status201Created)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<ActionResult<SimulationDto>> Create(CreateSimulationDto request, CancellationToken ct)
        {
            if (User.GetUserId() is not int userId)
                return Unauthorized();
            var result = await _simulations.CreateAsync(userId, request, ct);
            if (result.Error is ServiceError error)
                return FromError(error);
            return CreatedAtAction(nameof(Get), new { id = result.Value!.Id }, result.Value);
        }

        [HttpGet("{id:int}")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<SimulationDto>> Get(int id, CancellationToken ct)
        {
            if (User.GetUserId() is not int userId)
                return Unauthorized();
            var simulation = await _simulations.GetAsync(userId, id, ct);
            return simulation == null ? SimulationNotFound() : Ok(simulation);
        }

        [HttpDelete("{id:int}")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> Delete(int id, CancellationToken ct)
        {
            if (User.GetUserId() is not int userId)
                return Unauthorized();
            return await _simulations.DeleteAsync(userId, id, ct) ? NoContent() : SimulationNotFound();
        }

        [HttpPost("{id:int}/advance")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<SimulationDto>> Advance(int id, AdvanceSimulationDto request, CancellationToken ct)
        {
            if (User.GetUserId() is not int userId)
                return Unauthorized();
            var result = await _simulations.AdvanceAsync(userId, id, request.Weeks, ct);
            return result.Error is ServiceError error ? FromError(error) : Ok(result.Value);
        }

        /// <summary>Like /etfs, priced at the current date: only ETFs with a price that week.</summary>
        [HttpGet("{id:int}/market")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<IReadOnlyList<EtfSummaryDto>>> Market(int id, CancellationToken ct)
        {
            if (await FindAsync(id, ct) is not Portfolio simulation)
                return SimulationNotFound();
            var date = simulation.CurrentDate!.Value;
            var etfs = await _market.GetEtfsAsync(date, ct);
            return Ok(etfs.Where(e => e.LatestDate == date).ToList());
        }

        /// <summary>Weekly prices up to the current date; without `from`, the 5 years before it.</summary>
        [HttpGet("{id:int}/etfs/{symbol}/prices")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<IReadOnlyList<PricePointDto>>> Prices(int id, string symbol, [FromQuery] DateOnly? from, CancellationToken ct)
        {
            if (await FindAsync(id, ct) is not Portfolio simulation)
                return SimulationNotFound();
            var prices = await _market.GetPricesAsync(symbol, from, simulation.CurrentDate, ct);
            return prices == null
                ? Problem(statusCode: StatusCodes.Status404NotFound, title: $"ETF '{symbol.ToUpperInvariant()}' not found.")
                : Ok(prices);
        }

        /// <summary>Trades at the ETF's price of exactly the current week.</summary>
        [HttpPost("{id:int}/trades")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public async Task<ActionResult<TradeResultDto>> PlaceTrade(int id, TradeRequestDto request, CancellationToken ct)
        {
            if (await FindAsync(id, ct) is not Portfolio simulation)
                return SimulationNotFound();
            var result = await _trading.ExecuteTradeAsync(id, request, simulation.CurrentDate, ct);
            return result.Error is ServiceError error ? FromError(error) : Ok(result.Value);
        }

        [HttpGet("{id:int}/trades")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<PagedResult<TradeDto>>> Trades(
            int id,
            [FromQuery, Range(1, int.MaxValue)] int page = 1,
            [FromQuery, Range(1, 100)] int pageSize = 20,
            [FromQuery] string? symbol = null,
            CancellationToken ct = default)
        {
            if (await FindAsync(id, ct) is null)
                return SimulationNotFound();
            return Ok(await _trading.GetTradesAsync(id, page, pageSize, symbol, ct));
        }

        [HttpGet("{id:int}/history")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<IReadOnlyList<ValuePointDto>>> History(int id, CancellationToken ct)
        {
            if (await FindAsync(id, ct) is not Portfolio simulation)
                return SimulationNotFound();
            return Ok(await _trading.GetHistoryAsync(id, simulation.CurrentDate, ct));
        }

        private async Task<Portfolio?> FindAsync(int id, CancellationToken ct) =>
            User.GetUserId() is int userId ? await _simulations.FindAsync(userId, id, ct) : null;

        // Another user's simulation is reported as missing too, so ids reveal nothing
        private ObjectResult SimulationNotFound() =>
            Problem(statusCode: StatusCodes.Status404NotFound, title: "Simulation not found.");
    }
}
