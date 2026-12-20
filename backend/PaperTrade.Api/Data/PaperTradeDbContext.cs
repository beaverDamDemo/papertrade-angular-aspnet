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

        /// <summary>PostgreSQL setup shared by Program.cs and the design-time factory used by dotnet-ef.</summary>
        public static void ConfigureNpgsql(DbContextOptionsBuilder options, string? connectionString) =>
            options.UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable(MigrationsHistoryTable))
                .UseSnakeCaseNamingConvention();

        public DbSet<User> Users { get; set; }
        public DbSet<Etf> Etfs { get; set; }
        public DbSet<EtfPrice> EtfPrices { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<User>().ToTable(TablePrefix + "users");

            // One account per email. Enforced by PostgreSQL once a migration creates the index;
            // the in-memory provider ignores it, so AuthController also checks before inserting.
            modelBuilder.Entity<User>()
                .HasIndex(u => u.Email)
                .IsUnique();

            modelBuilder.Entity<Etf>(etf =>
            {
                etf.ToTable(TablePrefix + "etfs");
                etf.Property(e => e.Symbol).HasMaxLength(10);
                etf.HasIndex(e => e.Symbol).IsUnique();
                etf.Property(e => e.Name).HasMaxLength(200);
                etf.Property(e => e.AssetClass).HasConversion<string>().HasMaxLength(20);
                etf.Property(e => e.Region).HasMaxLength(50);
            });

            modelBuilder.Entity<EtfPrice>(price =>
            {
                price.ToTable(TablePrefix + "etf_prices");
                price.HasKey(p => new { p.EtfId, p.Date });
                price.HasIndex(p => p.Date);
                price.Property(p => p.Close).HasPrecision(18, 4);
                price.HasOne(p => p.Etf)
                    .WithMany(e => e.Prices)
                    .HasForeignKey(p => p.EtfId)
                    .OnDelete(DeleteBehavior.Cascade);
            });
        }
    }
}
