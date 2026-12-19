using AspNetDemoPortalAPI.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AspNetDemoPortalAPI.Controllers
{
    [ApiController]
    [Route("users")]
    [Authorize(Roles = "Admin")]
    public class UsersController : ControllerBase
    {
        private readonly DemoPortalContext _context;

        public UsersController(DemoPortalContext context)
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
            // Load the user's todos too, so they are deleted with it on every database provider
            var user = await _context.Users
                .Include(u => u.Todos)
                .SingleOrDefaultAsync(u => u.Id == id);
            if (user == null)
                return Problem(statusCode: StatusCodes.Status404NotFound, title: "User not found.");

            _context.Users.Remove(user);
            await _context.SaveChangesAsync();
            return NoContent();
        }
    }
}
