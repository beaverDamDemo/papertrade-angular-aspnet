using PaperTrade.Api.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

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
        public async Task<IActionResult> GetAllUsers()
        {
            var users = await _context.Users
                .Select(user => new
                {
                    user.Id,
                    user.Email,
                    user.Username,
                    user.Role,
                    user.CreatedAt
                })
                .ToListAsync();
            return Ok(users);
        }

        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteUser(int id)
        {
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
