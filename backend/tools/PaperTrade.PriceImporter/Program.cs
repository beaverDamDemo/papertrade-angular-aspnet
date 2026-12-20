// Downloads weekly adjusted closes for the PaperTrade ETF universe from the Yahoo Finance chart API and writes
// them as seed files for the API: Data/Seed/etfs.json and Data/Seed/prices/{SYMBOL}.csv.
//
// Usage: dotnet run --project backend/tools/PaperTrade.PriceImporter -- [--out <seedDir>] [SYMBOL ...]

using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using PaperTrade.PriceImporter;

string? outDir = null;
var requested = new List<string>();
for (var i = 0; i < args.Length; i++)
{
    if (args[i] == "--out" && i + 1 < args.Length)
        outDir = args[++i];
    else
        requested.Add(args[i].ToUpperInvariant());
}

outDir ??= FindDefaultSeedDir();
if (outDir == null)
{
    Console.Error.WriteLine("Could not find backend/PaperTrade.Api/Data/Seed from the current directory; pass --out <seedDir>.");
    return 1;
}

var unknown = requested.Where(s => EtfUniverse.Funds.All(f => f.Symbol != s)).ToList();
if (unknown.Count > 0)
{
    Console.Error.WriteLine($"Unknown symbol(s): {string.Join(", ", unknown)}. Known: {string.Join(", ", EtfUniverse.Funds.Select(f => f.Symbol))}");
    return 1;
}

var symbols = requested.Count > 0 ? requested : EtfUniverse.Funds.Select(f => f.Symbol).ToList();
var pricesDir = Path.Combine(outDir, "prices");
Directory.CreateDirectory(pricesDir);
Console.WriteLine($"Writing to {Path.GetFullPath(outDir)}");

var etfsPath = Path.Combine(outDir, "etfs.json");
var jsonOptions = new JsonSerializerOptions
{
    PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    WriteIndented = true,
    Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping // keep "&" readable in fund names
};
var existingNames = File.Exists(etfsPath)
    ? JsonSerializer.Deserialize<List<EtfSeed>>(File.ReadAllText(etfsPath), jsonOptions)!.ToDictionary(e => e.Symbol, e => e.Name)
    : new Dictionary<string, string>();

using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
http.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0");
var downloader = new YahooDownloader(http, Console.WriteLine);
var today = DateOnly.FromDateTime(DateTime.UtcNow);

var failed = new List<string>();
var names = new Dictionary<string, string>(existingNames);
foreach (var symbol in symbols)
{
    var fund = EtfUniverse.Funds.Single(f => f.Symbol == symbol);
    var result = await downloader.DownloadAsync(symbol, today);
    if (result == null)
    {
        failed.Add(symbol);
        continue;
    }

    var csvPath = Path.Combine(pricesDir, symbol + ".csv");
    using (var writer = new StreamWriter(csvPath) { NewLine = "\n" })
    {
        writer.WriteLine("date,close");
        foreach (var row in result.Rows)
            writer.WriteLine($"{row.Date:yyyy-MM-dd},{row.Close.ToString("0.0000", CultureInfo.InvariantCulture)}");
    }

    var name = fund.Name;
    if (!string.IsNullOrWhiteSpace(result.LongName) && result.LongName != fund.Name)
    {
        Console.WriteLine($"  {symbol}: Yahoo longName \"{result.LongName}\" differs from \"{fund.Name}\"; using Yahoo's.");
        name = result.LongName;
    }
    names[symbol] = name;

    Console.WriteLine($"  {symbol}: {result.Rows.Count} weeks, {result.Rows[0].Date:yyyy-MM-dd} {result.Rows[0].Close} .. " +
                      $"{result.Rows[^1].Date:yyyy-MM-dd} {result.Rows[^1].Close}");
    await Task.Delay(TimeSpan.FromSeconds(1));
}

// etfs.json always lists the whole universe; funds never downloaded keep the spec name
var seeds = EtfUniverse.Funds
    .Select(f => new EtfSeed(f.Symbol, names.GetValueOrDefault(f.Symbol, f.Name), f.AssetClass, f.Region))
    .ToList();
File.WriteAllText(etfsPath, JsonSerializer.Serialize(seeds, jsonOptions) + "\n");

if (failed.Count > 0)
{
    Console.Error.WriteLine($"Failed: {string.Join(", ", failed)}");
    return 2;
}

Console.WriteLine("Done.");
return 0;

static string? FindDefaultSeedDir()
{
    for (var dir = new DirectoryInfo(Directory.GetCurrentDirectory()); dir != null; dir = dir.Parent)
    {
        foreach (var candidate in new[] { Path.Combine(dir.FullName, "backend", "PaperTrade.Api"), Path.Combine(dir.FullName, "PaperTrade.Api") })
        {
            if (File.Exists(Path.Combine(candidate, "PaperTrade.Api.csproj")))
                return Path.Combine(candidate, "Data", "Seed");
        }
    }
    return null;
}
