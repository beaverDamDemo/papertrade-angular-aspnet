using PaperTrade.Api.Data;
using PaperTrade.Api.Dto;
using PaperTrade.Api.Extensions;
using PaperTrade.Api.Models;
using PaperTrade.Api.Options;
using PaperTrade.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using System.Security.Claims;

namespace PaperTrade.Api.Controllers
{
    [ApiController]
    [Route("auth")]
    public class AuthController : ControllerBase
    {
        private const string EmailTakenMessage = "Email is already registered.";

        private readonly PaperTradeDbContext _context;
        private readonly ITokenService _tokenService;
        private readonly ILogger<AuthController> _logger;
        private readonly TradingSettings _trading;

        public AuthController(PaperTradeDbContext context, ITokenService tokenService, ILogger<AuthController> logger,
            IOptions<TradingSettings> trading)
        {
            _context = context;
            _tokenService = tokenService;
            _logger = logger;
            _trading = trading.Value;
        }

        [HttpPost("register")]
        [EnableRateLimiting(RateLimitPolicies.Auth)]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<ActionResult<AuthResponseDto>> Register(RegisterDto dto)
        {
            if (await _context.Users.AnyAsync(u => u.Email == dto.Email))
                return EmailTaken();

            var user = new User
            {
                Email = dto.Email,
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(dto.Password),
                Username = dto.Username,
                CreatedAt = DateTime.UtcNow
            };
            // The live portfolio is saved together with the user
            user.Portfolios.Add(Portfolio.CreateLive(_trading.StartingCash));

            _context.Users.Add(user);
            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                // Two registrations with the same email at the same moment: the unique index rejects the second
                return EmailTaken();
            }

            return Ok(ToResponse(user));
        }

        [HttpPost("login")]
        [EnableRateLimiting(RateLimitPolicies.Auth)]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        public async Task<ActionResult<AuthResponseDto>> Login(UserDto dto)
        {
            var user = await _context.Users.SingleOrDefaultAsync(u => u.Email == dto.Email);
            if (user == null || !BCrypt.Net.BCrypt.Verify(dto.Password, user.PasswordHash))
                return Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Invalid credentials.");

            return Ok(ToResponse(user));
        }

        [HttpGet("profile")]
        [Authorize]
        public IActionResult GetProfile()
        {
            var username = User.Identity?.Name;
            var email = User.FindFirst(ClaimTypes.Email)?.Value;

            if (string.IsNullOrWhiteSpace(username))
            {
                _logger.LogWarning("User.Identity.Name is missing or empty for an authenticated request.");
                return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Username is missing from the authentication context.");
            }

            _logger.LogInformation("[PROFILE ACCESS] User '{Username}' accessed their profile", username);
            return Ok(new { username, email });
        }

        private AuthResponseDto ToResponse(User user) =>
            new(_tokenService.CreateToken(user), user.Username, user.Role);

        /// <summary>Same 400 validation-problem shape as the [Required]/[EmailAddress] errors, on the Email field.</summary>
        private ActionResult EmailTaken()
        {
            ModelState.AddModelError(nameof(RegisterDto.Email), EmailTakenMessage);
            return ValidationProblem(ModelState);
        }
    }
}
