using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace PaperTrade.Api.Data
{
    /// <summary>
    /// Used only by the dotnet-ef tools, so migrations always target PostgreSQL regardless of UseInMemory.
    /// The connection string is a local placeholder: `migrations add` never connects, and commands that do
    /// (`database update`) should pass the real one with `--connection "..."`.
    /// </summary>
    public class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<PaperTradeDbContext>
    {
        private const string PlaceholderConnection =
            "Host=localhost;Port=5432;Database=papertrade;Username=postgres;Password=postgres";

        public PaperTradeDbContext CreateDbContext(string[] args)
        {
            var options = new DbContextOptionsBuilder<PaperTradeDbContext>();
            PaperTradeDbContext.ConfigureNpgsql(options, PlaceholderConnection);
            return new PaperTradeDbContext(options.Options);
        }
    }
}
