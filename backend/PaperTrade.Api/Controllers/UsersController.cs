using PaperTrade.Api.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PaperTrade.Api.Dto;
using PaperTrade.Api.Extensions;

namespace PaperTrade.Api.Controllers
{
    [ApiController]
    [Route("users")]
    [Authorize(Roles = "Admin")]
    public class UsersController : ControllerBase
    {
        private readonly PaperTradeDbContext _context;

        public UsersController(PaperTradeDbContext context)
        {
            _context = context;
        }

        [HttpGet]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<ActionResult<IReadOnlyList<AdminUserDto>>> GetAllUsers()
        {
            var users = await _context.Users
                .OrderBy(u => u.Id)
                .Select(u => new AdminUserDto(u.Id, u.Email, u.Username, u.Role, u.CreatedAt))
                .ToListAsync();
            return Ok(users);
        }

        [HttpDelete("{id}")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> DeleteUser(int id)
        {
            // An admin deleting their own account would lock themselves out mid-session
            if (User.GetUserId() == id)
                return Problem(statusCode: StatusCodes.Status400BadRequest, title: "You cannot delete your own account.");

            // Load the portfolio graph so it is deleted with the user on every provider (in-memory has no FK cascade)
            var user = await _context.Users
                .Include(u => u.Portfolios).ThenInclude(p => p.Holdings)
                .Include(u => u.Portfolios).ThenInclude(p => p.Trades)
                .SingleOrDefaultAsync(u => u.Id == id);
            if (user == null)
                return Problem(statusCode: StatusCodes.Status404NotFound, title: "User not found.");

            _context.Users.Remove(user);
            await _context.SaveChangesAsync();
            return NoContent();
        }
    }
}
