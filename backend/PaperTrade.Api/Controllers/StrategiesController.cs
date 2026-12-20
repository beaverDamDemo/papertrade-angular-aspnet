using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using PaperTrade.Api.Dto;
using PaperTrade.Api.Extensions;
using PaperTrade.Api.Services;

namespace PaperTrade.Api.Controllers
{
    /// <summary>Strategy simulator: compares up to 4 investment plans over a past period.</summary>
    [ApiController]
    [Route("strategies")]
    [Authorize]
    public class StrategiesController : ControllerBase
    {
        private readonly IStrategyService _strategies;

        public StrategiesController(IStrategyService strategies) => _strategies = strategies;

        [HttpPost("backtest")]
        [EnableRateLimiting(RateLimitPolicies.Backtest)]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
        public async Task<ActionResult<BacktestResultDto>> Backtest(BacktestRequestDto request, CancellationToken ct)
        {
            var outcome = await _strategies.BacktestAsync(request, ct);
            if (outcome.IsValid)
                return Ok(outcome.Result);

            foreach (var (key, messages) in outcome.Errors)
                foreach (var message in messages)
                    ModelState.AddModelError(key, message);
            return ValidationProblem(ModelState);
        }
    }
}
