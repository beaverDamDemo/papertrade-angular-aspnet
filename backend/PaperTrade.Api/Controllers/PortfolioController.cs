using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PaperTrade.Api.Dto;
using PaperTrade.Api.Extensions;
using PaperTrade.Api.Services;

namespace PaperTrade.Api.Controllers
{
    /// <summary>The signed-in user's live portfolio, traded at the latest weekly prices.</summary>
    [ApiController]
    [Route("portfolio")]
    [Authorize]
    public class PortfolioController : ApiControllerBase
    {
        private readonly IPortfolioService _portfolios;
        private readonly ITradingService _trading;

        public PortfolioController(IPortfolioService portfolios, ITradingService trading)
        {
            _portfolios = portfolios;
            _trading = trading;
        }

        [HttpGet]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<ActionResult<PortfolioDto>> GetPortfolio(CancellationToken ct)
        {
            if (await LivePortfolioIdAsync(ct) is not int id)
                return Unauthorized();
            return Ok(await _trading.GetPortfolioAsync(id, ct: ct));
        }

        [HttpPost("trades")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public async Task<ActionResult<TradeResultDto>> PlaceTrade(TradeRequestDto request, CancellationToken ct)
        {
            if (await LivePortfolioIdAsync(ct) is not int id)
                return Unauthorized();
            var result = await _trading.ExecuteTradeAsync(id, request, ct: ct);
            return result.Error is ServiceError error ? FromError(error) : Ok(result.Value);
        }

        [HttpGet("trades")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<ActionResult<PagedResult<TradeDto>>> GetTrades(
            [FromQuery, Range(1, int.MaxValue)] int page = 1,
            [FromQuery, Range(1, 100)] int pageSize = 20,
            [FromQuery] string? symbol = null,
            CancellationToken ct = default)
        {
            if (await LivePortfolioIdAsync(ct) is not int id)
                return Unauthorized();
            return Ok(await _trading.GetTradesAsync(id, page, pageSize, symbol, ct));
        }

        /// <summary>Weekly value, cash and cost basis from the first trade week to the latest price week.</summary>
        [HttpGet("history")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<ActionResult<IReadOnlyList<ValuePointDto>>> GetHistory(CancellationToken ct)
        {
            if (await LivePortfolioIdAsync(ct) is not int id)
                return Unauthorized();
            return Ok(await _trading.GetHistoryAsync(id, ct: ct));
        }

        [HttpPost("reset")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<ActionResult<PortfolioDto>> Reset(CancellationToken ct)
        {
            if (await LivePortfolioIdAsync(ct) is not int id)
                return Unauthorized();
            return Ok(await _trading.ResetAsync(id, ct));
        }

        private async Task<int?> LivePortfolioIdAsync(CancellationToken ct) =>
            User.GetUserId() is int userId ? (await _portfolios.GetOrCreateLiveAsync(userId, ct)).Id : null;
    }
}
