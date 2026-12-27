using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using PaperTrade.Api.Dto;
using PaperTrade.Api.Extensions;
using PaperTrade.Api.Services.Prices;

namespace PaperTrade.Api.Controllers
{
    [ApiController]
    [Route("admin")]
    [Authorize(Roles = "Admin")]
    public class AdminController : ControllerBase
    {
        private readonly IPriceAdminService _prices;

        public AdminController(IPriceAdminService prices) => _prices = prices;

        /// <summary>Per ETF: first and latest stored price week the number of weeks, and the latest daily price.</summary>
        [HttpGet("prices/status")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<ActionResult<IReadOnlyList<PriceStatusDto>>> PriceStatus(CancellationToken ct) =>
            Ok(await _prices.GetStatusAsync(ct));

        /// <summary>Downloads new days and weeks from Yahoo and appends them. Allowed once per 10 minutes.</summary>
        [HttpPost("prices/refresh")]
        [EnableRateLimiting(RateLimitPolicies.PriceRefresh)]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
        public async Task<ActionResult<PriceRefreshResultDto>> RefreshPrices(CancellationToken ct) =>
            Ok(await _prices.RefreshAsync(ct: ct));
    }
}
