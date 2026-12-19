using AspNetDemoPortalAPI.Models;
using Microsoft.EntityFrameworkCore;

namespace AspNetDemoPortalAPI.Data
{
    public class DemoPortalContext : DbContext
    {
        public DemoPortalContext(DbContextOptions<DemoPortalContext> options) : base(options)
        {
        }

        public DbSet<User> Users { get; set; }
        public DbSet<Todo> Todos { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // One account per email. Enforced by PostgreSQL once a migration creates the index;
            // the in-memory provider ignores it, so AuthController also checks before inserting.
            modelBuilder.Entity<User>()
                .HasIndex(u => u.Email)
                .IsUnique();

            // Deleting a user deletes their todos
            modelBuilder.Entity<Todo>()
                .HasOne(t => t.User)
                .WithMany(u => u.Todos)
                .HasForeignKey(t => t.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
