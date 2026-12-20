using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using PaperTrade.Api.Models;

namespace PaperTrade.Api.Data
{
    /// <summary>
    /// Loads ETFs and weekly prices from Data/Seed (etfs.json and prices/{SYMBOL}.csv, written by the price
    /// importer) at startup. Inserts missing ETFs with all their prices, and for known ETFs only the weeks newer
    /// than the latest stored one, so it is cheap to run on every start.
    /// </summary>
    public static class PriceSeeder
    {
        private const int BatchSize = 5000;

        private record EtfSeed(string Symbol, string Name, AssetClass AssetClass, string Region);

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNameCaseInsensitive = true,
            Converters = { new JsonStringEnumConverter() }
        };

        public static string DefaultSeedDirectory => Path.Combine(AppContext.BaseDirectory, "Data", "Seed");

        public static async Task SeedAsync(IServiceProvider services, ILogger logger, string? seedDirectory = null)
        {
            seedDirectory ??= DefaultSeedDirectory;
            var etfsPath = Path.Combine(seedDirectory, "etfs.json");
            if (!File.Exists(etfsPath))
            {
                logger.LogWarning("Price seed file {Path} not found; no ETFs seeded.", etfsPath);
                return;
            }

            using var scope = services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<PaperTradeDbContext>();
            db.ChangeTracker.AutoDetectChangesEnabled = false;

            try
            {
                var stopwatch = Stopwatch.StartNew();
                var seeds = JsonSerializer.Deserialize<List<EtfSeed>>(await File.ReadAllTextAsync(etfsPath), JsonOptions) ?? [];
                var existing = await db.Etfs.AsNoTracking().ToDictionaryAsync(e => e.Symbol);
                var latestDates = await db.EtfPrices
                    .GroupBy(p => p.EtfId)
                    .Select(g => new { EtfId = g.Key, Latest = g.Max(p => p.Date) })
                    .ToDictionaryAsync(x => x.EtfId, x => x.Latest);

                int etfsAdded = 0, pricesAdded = 0;
                var pending = new List<EtfPrice>(BatchSize);
                foreach (var seed in seeds)
                {
                    var csvPath = Path.Combine(seedDirectory, "prices", seed.Symbol + ".csv");
                    if (!File.Exists(csvPath))
                    {
                        logger.LogWarning("No price file for {Symbol} at {Path}; skipped.", seed.Symbol, csvPath);
                        continue;
                    }
                    var rows = ReadCsv(csvPath);
                    if (rows.Count == 0)
                        continue;

                    if (!existing.TryGetValue(seed.Symbol, out var etf))
                    {
                        etf = new Etf
                        {
                            Symbol = seed.Symbol,
                            Name = seed.Name,
                            AssetClass = seed.AssetClass,
                            Region = seed.Region,
                            FirstPriceDate = rows[0].Date
                        };
                        db.Etfs.Add(etf);
                        await db.SaveChangesAsync(); // assigns etf.Id
                        db.ChangeTracker.Clear();
                        etfsAdded++;
                    }

                    var after = latestDates.TryGetValue(etf.Id, out var latest) ? latest : DateOnly.MinValue;
                    foreach (var (date, close) in rows)
                    {
                        if (date <= after)
                            continue;
                        pending.Add(new EtfPrice { EtfId = etf.Id, Date = date, Close = close });
                        if (pending.Count == BatchSize)
                            pricesAdded += await FlushAsync(db, pending);
                    }
                }
                pricesAdded += await FlushAsync(db, pending);

                logger.LogInformation("Price seeding: {EtfsAdded} ETFs and {PricesAdded} weekly prices added in {Elapsed} ms.",
                    etfsAdded, pricesAdded, stopwatch.ElapsedMilliseconds);
            }
            catch (Exception ex)
            {
                // e.g. the database is unreachable or the tables do not exist yet: keep the app running
                logger.LogError(ex, "Could not seed ETF prices.");
            }
        }

        private static async Task<int> FlushAsync(PaperTradeDbContext db, List<EtfPrice> pending)
        {
            if (pending.Count == 0)
                return 0;
            db.EtfPrices.AddRange(pending);
            await db.SaveChangesAsync();
            db.ChangeTracker.Clear();
            var count = pending.Count;
            pending.Clear();
            return count;
        }

        /// <summary>Reads a "date,close" CSV in ascending date order.</summary>
        internal static List<(DateOnly Date, decimal Close)> ReadCsv(string path)
        {
            var rows = new List<(DateOnly, decimal)>();
            foreach (var line in File.ReadLines(path).Skip(1))
            {
                var trimmed = line.Trim();
                if (trimmed.Length == 0)
                    continue;
                var parts = trimmed.Split(',');
                rows.Add((DateOnly.ParseExact(parts[0], "yyyy-MM-dd", CultureInfo.InvariantCulture),
                          decimal.Parse(parts[1], NumberStyles.Number, CultureInfo.InvariantCulture)));
            }
            rows.Sort((a, b) => a.Item1.CompareTo(b.Item1));
            return rows;
        }
    }
}
