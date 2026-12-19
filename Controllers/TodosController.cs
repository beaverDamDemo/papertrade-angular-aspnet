using AspNetDemoPortalAPI.Data;
using AspNetDemoPortalAPI.Dto;
using AspNetDemoPortalAPI.Extensions;
using AspNetDemoPortalAPI.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AspNetDemoPortalAPI.Controllers
{
    [ApiController]
    [Route("[controller]")]
    [Authorize]
    public class TodosController : ControllerBase
    {
        private readonly DemoPortalContext _context;
        public TodosController(DemoPortalContext context)
        {
            _context = context;
        }

        [HttpGet]
        public async Task<ActionResult<List<TodoDto>>> GetUserTodos()
        {
            if (User.GetUserId() is not int userId)
                return Unauthorized();

            var todos = await _context.Todos
                .Where(t => t.UserId == userId)
                .Select(t => new TodoDto
                {
                    Id = t.Id,
                    Name = t.Name,
                    Description = t.Description,
                    Completed = t.Completed,
                    CreatedAt = t.CreatedAt
                })
                .ToListAsync();

            return Ok(todos);
        }

        [HttpGet("{id}")]
        public async Task<ActionResult<TodoDto>> GetTodoById(int id)
        {
            var todo = await FindOwnTodoAsync(id);
            if (todo == null)
                return NotFound();

            return Ok(ToDto(todo));
        }

        [HttpPost]
        public async Task<ActionResult<TodoDto>> CreateTodo(CreateTodoDto dto)
        {
            if (User.GetUserId() is not int userId)
                return Unauthorized();

            var todo = new Todo
            {
                Name = dto.Name,
                Description = dto.Description ?? string.Empty,
                Completed = false,
                UserId = userId
            };

            _context.Todos.Add(todo);
            await _context.SaveChangesAsync();

            // 201 Created with the new todo in the body and a Location header pointing to it
            return CreatedAtAction(nameof(GetTodoById), new { id = todo.Id }, ToDto(todo));
        }

        [HttpPut("{id}/completed")]
        public async Task<ActionResult<TodoDto>> UpdateTodoCompleted(int id, UpdateTodoCompletedDto dto)
        {
            var todo = await FindOwnTodoAsync(id);
            if (todo == null)
                return NotFound();

            todo.Completed = dto.Completed;
            await _context.SaveChangesAsync();

            return Ok(ToDto(todo));
        }

        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteTodo(int id)
        {
            var todo = await FindOwnTodoAsync(id);
            if (todo == null)
                return NotFound();

            _context.Todos.Remove(todo);
            await _context.SaveChangesAsync();
            return NoContent();
        }

        /// <summary>
        /// Finds a todo that belongs to the current user; returns null if it does not exist or belongs to someone else.
        /// </summary>
        private async Task<Todo?> FindOwnTodoAsync(int id)
        {
            if (User.GetUserId() is not int userId)
                return null;

            return await _context.Todos.SingleOrDefaultAsync(t => t.Id == id && t.UserId == userId);
        }

        private static TodoDto ToDto(Todo todo) => new()
        {
            Id = todo.Id,
            Name = todo.Name,
            Description = todo.Description,
            Completed = todo.Completed,
            CreatedAt = todo.CreatedAt
        };
    }
}
