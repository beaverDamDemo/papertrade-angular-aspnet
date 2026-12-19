using System.ComponentModel.DataAnnotations.Schema;

namespace AspNetDemoPortalAPI.Models
{
    // All tables use the AspNet prefix (see User -> AspNetUsers)
    [Table("AspNetTodos")]
    public class Todo
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public bool Completed { get; set; } = false;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public int UserId { get; set; }
        public User User { get; set; } = null!;
    }
}
