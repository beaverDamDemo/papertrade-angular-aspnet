using AspNetDemoPortalAPI.Data;
using AspNetDemoPortalAPI.Dto;
using AspNetDemoPortalAPI.Extensions;
using AspNetDemoPortalAPI.Models;
using AspNetDemoPortalAPI.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace AspNetDemoPortalAPI.Controllers
{
    [ApiController]
    [Route("auth")]
    public class AuthController : ControllerBase
    {
        private const string EmailTakenMessage = "Email is already registered.";

        private readonly DemoPortalContext _context;
        private readonly ITokenService _tokenService;
        private readonly ILogger<AuthController> _logger;

        public AuthController(DemoPortalContext context, ITokenService tokenService, ILogger<AuthController> logger)
        {
            _context = context;
            _tokenService = tokenService;
            _logger = logger;
        }

        [HttpPost("register")]
        [EnableRateLimiting(RateLimitPolicies.Auth)]
        public async Task<IActionResult> Register(RegisterDto dto)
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

            return Ok(new { token = _tokenService.CreateToken(user), username = user.Username });
        }

        [HttpPost("login")]
        [EnableRateLimiting(RateLimitPolicies.Auth)]
        public async Task<IActionResult> Login(UserDto dto)
        {
            var user = await _context.Users.SingleOrDefaultAsync(u => u.Email == dto.Email);
            if (user == null || !BCrypt.Net.BCrypt.Verify(dto.Password, user.PasswordHash))
                return Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Invalid credentials.");

            return Ok(new { token = _tokenService.CreateToken(user), username = user.Username });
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

        /// <summary>Same 400 validation-problem shape as the [Required]/[EmailAddress] errors, on the Email field.</summary>
        private IActionResult EmailTaken()
        {
            ModelState.AddModelError(nameof(RegisterDto.Email), EmailTakenMessage);
            return ValidationProblem(ModelState);
        }
    }
}
