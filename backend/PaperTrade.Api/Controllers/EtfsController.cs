using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PaperTrade.Api.Dto;
using PaperTrade.Api.Services;

namespace PaperTrade.Api.Controllers
{
    /// <summary>Public market data: the ETF list, one ETF, and its weekly and daily prices.</summary>
    [ApiController]
    [Route("etfs")]
    [AllowAnonymous]
    public class EtfsController : ControllerBase
    {
        private readonly IMarketService _market;

        public EtfsController(IMarketService market) => _market = market;

        [HttpGet]
        public async Task<ActionResult<IReadOnlyList<EtfSummaryDto>>> GetEtfs(CancellationToken ct) =>
            Ok(await _market.GetEtfsAsync(ct: ct));

        [HttpGet("{symbol}")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<EtfDetailDto>> GetEtf(string symbol, CancellationToken ct)
        {
            var etf = await _market.GetEtfAsync(symbol, ct: ct);
            return etf == null ? EtfNotFound(symbol) : Ok(etf);
        }

        /// <summary>Weekly prices from <paramref name="from"/> to <paramref name="to"/>; default the last 5 years.</summary>
        [HttpGet("{symbol}/prices")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<IReadOnlyList<PricePointDto>>> GetPrices(
            string symbol, [FromQuery] DateOnly? from, [FromQuery] DateOnly? to, CancellationToken ct)
        {
            if (from > to)
            {
                ModelState.AddModelError(nameof(from), "'from' must be on or before 'to'.");
                return ValidationProblem(ModelState);
            }

            var prices = await _market.GetPricesAsync(symbol, from, to, ct);
            return prices == null ? EtfNotFound(symbol) : Ok(prices);
        }

        /// <summary>Daily closes of the last year; empty until the first automatic price update.</summary>
        [HttpGet("{symbol}/daily-prices")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<IReadOnlyList<PricePointDto>>> GetDailyPrices(string symbol, CancellationToken ct)
        {
            var prices = await _market.GetDailyPricesAsync(symbol, ct);
            return prices == null ? EtfNotFound(symbol) : Ok(prices);
        }

        private ObjectResult EtfNotFound(string symbol) =>
            Problem(statusCode: StatusCodes.Status404NotFound, title: $"ETF '{symbol.ToUpperInvariant()}' not found.");
    }
}
