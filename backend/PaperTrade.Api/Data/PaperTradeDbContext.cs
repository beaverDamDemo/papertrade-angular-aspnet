using PaperTrade.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace PaperTrade.Api.Data
{
    public class PaperTradeDbContext : DbContext
    {
        /// <summary>
        /// Every table of this app starts with this prefix, so it can share a PostgreSQL database with other projects.
        /// Column names are snake_case (UseSnakeCaseNamingConvention in Program.cs).
        /// </summary>
        public const string TablePrefix = "papertrade_";
        public const string MigrationsHistoryTable = TablePrefix + "ef_migrations_history";

        public PaperTradeDbContext(DbContextOptions<PaperTradeDbContext> options) : base(options)
        {
        }

        public DbSet<User> Users { get; set; }
        public DbSet<Todo> Todos { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<User>().ToTable(TablePrefix + "users");
            modelBuilder.Entity<Todo>().ToTable(TablePrefix + "todos");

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
