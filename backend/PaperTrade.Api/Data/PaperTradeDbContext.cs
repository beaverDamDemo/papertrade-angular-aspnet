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
        public DbSet<EtfDailyPrice> EtfDailyPrices { get; set; }
        public DbSet<EtfDividend> EtfDividends { get; set; }
        public DbSet<PortfolioDividend> PortfolioDividends { get; set; }
        public DbSet<Portfolio> Portfolios { get; set; }
        public DbSet<Holding> Holdings { get; set; }
        public DbSet<Trade> Trades { get; set; }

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

            modelBuilder.Entity<EtfDailyPrice>(price =>
            {
                price.ToTable(TablePrefix + "etf_daily_prices");
                price.HasKey(p => new { p.EtfId, p.Date });
                price.HasIndex(p => p.Date);
                price.Property(p => p.Close).HasPrecision(18, 4);
                price.HasOne(p => p.Etf)
                    .WithMany()
                    .HasForeignKey(p => p.EtfId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<EtfDividend>(dividend =>
            {
                dividend.ToTable(TablePrefix + "etf_dividends");
                dividend.HasKey(d => new { d.EtfId, d.ExDate });
                dividend.Property(d => d.AmountPerShare).HasPrecision(18, 6);
                dividend.HasOne(d => d.Etf)
                    .WithMany()
                    .HasForeignKey(d => d.EtfId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<PortfolioDividend>(dividend =>
            {
                dividend.ToTable(TablePrefix + "portfolio_dividends");
                dividend.HasKey(d => new { d.PortfolioId, d.EtfId, d.ExDate });
                dividend.Property(d => d.Quantity).HasPrecision(18, 6);
                dividend.Property(d => d.AmountPerShare).HasPrecision(18, 6);
                dividend.Property(d => d.Total).HasPrecision(18, 2);
                dividend.HasOne(d => d.Portfolio)
                    .WithMany()
                    .HasForeignKey(d => d.PortfolioId)
                    .OnDelete(DeleteBehavior.Cascade);
                dividend.HasOne(d => d.Etf)
                    .WithMany()
                    .HasForeignKey(d => d.EtfId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            // Money numeric(18,2), prices numeric(18,4), quantities numeric(18,6)
            modelBuilder.Entity<Portfolio>(portfolio =>
            {
                portfolio.ToTable(TablePrefix + "portfolios");
                portfolio.Property(p => p.Kind).HasConversion<string>().HasMaxLength(20);
                portfolio.Property(p => p.Name).HasMaxLength(100);
                portfolio.Property(p => p.Cash).HasPrecision(18, 2);
                portfolio.Property(p => p.StartingCash).HasPrecision(18, 2);
                portfolio.Property(p => p.Version).IsConcurrencyToken();
                portfolio.HasIndex(p => new { p.UserId, p.Kind });
                portfolio.HasOne(p => p.User)
                    .WithMany(u => u.Portfolios)
                    .HasForeignKey(p => p.UserId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<Holding>(holding =>
            {
                holding.ToTable(TablePrefix + "holdings");
                holding.HasKey(h => new { h.PortfolioId, h.EtfId });
                holding.Property(h => h.Quantity).HasPrecision(18, 6);
                holding.Property(h => h.AverageCost).HasPrecision(18, 4);
                holding.HasOne(h => h.Portfolio)
                    .WithMany(p => p.Holdings)
                    .HasForeignKey(h => h.PortfolioId)
                    .OnDelete(DeleteBehavior.Cascade);
                holding.HasOne(h => h.Etf)
                    .WithMany()
                    .HasForeignKey(h => h.EtfId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<Trade>(trade =>
            {
                trade.ToTable(TablePrefix + "trades");
                trade.Property(t => t.Side).HasConversion<string>().HasMaxLength(10);
                trade.Property(t => t.Quantity).HasPrecision(18, 6);
                trade.Property(t => t.Price).HasPrecision(18, 4);
                trade.Property(t => t.Fee).HasPrecision(18, 2);
                trade.Property(t => t.Total).HasPrecision(18, 2);
                trade.Property(t => t.RealizedPnl).HasPrecision(18, 2);
                trade.HasIndex(t => new { t.PortfolioId, t.ExecutedAt });
                trade.HasOne(t => t.Portfolio)
                    .WithMany(p => p.Trades)
                    .HasForeignKey(t => t.PortfolioId)
                    .OnDelete(DeleteBehavior.Cascade);
                trade.HasOne(t => t.Etf)
                    .WithMany()
                    .HasForeignKey(t => t.EtfId)
                    .OnDelete(DeleteBehavior.Restrict);
            });
        }
    }
}
