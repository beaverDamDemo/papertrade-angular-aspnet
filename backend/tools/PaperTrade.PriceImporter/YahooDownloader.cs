using System.Text.Json;

namespace PaperTrade.PriceImporter;

public record PriceRow(DateOnly Date, decimal Close);

/// <summary>A dividend per share in the currency of the prices.</summary>
public record DividendRow(DateOnly ExDate, decimal Amount);

/// <summary>Dividends are filled in by the daily download only.</summary>
public record DownloadResult(string? LongName, IReadOnlyList<PriceRow> Rows, IReadOnlyList<DividendRow>? Dividends = null);

/// <summary>Weekly adjusted closes and daily closes from the Yahoo Finance chart API, one symbol per call.</summary>
public class YahooDownloader
{
    // 2000-01-03, a Monday. Yahoo aligns weekly bars to the weekday of period1, so it must be a Monday.
    private const long Period1 = 946857600;
    private const int MaxAttempts = 3;
    // Exchange-local time from which the running day's price counts as its close (London and New York close earlier)
    private static readonly TimeOnly DayIsFinal = new(18, 0);

    // European (UCITS) funds: their US-dollar lines on the London exchange, which Yahoo lists with an ".L" suffix
    private static readonly HashSet<string> LondonSymbols =
        ["CSPX", "CNDX", "IWDA", "VWRA", "EIMI", "VEUD", "WSML", "IUIT", "VHYD", "AGGU", "IBTA", "IGLN"];

    private readonly HttpClient _http;
    private readonly Action<string> _log;

    public YahooDownloader(HttpClient http, Action<string> log)
    {
        _http = http;
        _log = log;
    }

    /// <summary>Returns the complete weeks up to <paramref name="today"/>, or null after 3 failed attempts.</summary>
    public Task<DownloadResult?> DownloadAsync(string symbol, DateOnly today) =>
        FetchAsync(symbol, "1wk", Period1, root => Parse(symbol, root, today));

    /// <summary>
    /// Returns the real closes (not dividend-adjusted) of finished trading days since <paramref name="from"/> and the
    /// dividends of that period, or null after 3 failed attempts.
    /// </summary>
    public Task<DownloadResult?> DownloadDailyAsync(string symbol, DateOnly from, DateTimeOffset now) =>
        FetchAsync(symbol, "1d", new DateTimeOffset(from.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero).ToUnixTimeSeconds(),
            root => ParseDaily(root, now));

    private async Task<DownloadResult?> FetchAsync(string symbol, string interval, long period1, Func<JsonElement, DownloadResult> parse)
    {
        var period2 = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var url = $"https://query1.finance.yahoo.com/v8/finance/chart/{Uri.EscapeDataString(YahooSymbol(symbol))}" +
                  $"?interval={interval}&period1={period1}&period2={period2}&events=div,split";

        for (var attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            try
            {
                using var response = await _http.GetAsync(url);
                response.EnsureSuccessStatusCode();
                await using var stream = await response.Content.ReadAsStreamAsync();
                using var json = await JsonDocument.ParseAsync(stream);
                return parse(json.RootElement);
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or InvalidDataException)
            {
                _log($"  {symbol}: attempt {attempt} failed: {ex.Message}");
                if (attempt < MaxAttempts)
                    await Task.Delay(TimeSpan.FromSeconds(2 * attempt * attempt));
            }
        }
        return null;
    }

    public static string YahooSymbol(string symbol) => LondonSymbols.Contains(symbol) ? symbol + ".L" : symbol;

    private static (JsonElement Result, string? LongName, TimeZoneInfo Zone) ReadHeader(JsonElement root)
    {
        var result = root.GetProperty("chart").GetProperty("result")[0];
        var meta = result.GetProperty("meta");
        var longName = meta.TryGetProperty("longName", out var ln) ? ln.GetString() : null;

        // Portfolios are in US dollars and nothing converts currencies
        var currency = meta.TryGetProperty("currency", out var cur) ? cur.GetString() : null;
        if (currency != "USD")
            throw new InvalidDataException($"prices are in {currency ?? "an unknown currency"}, expected USD");

        // Bars are stamped in exchange time. meta.gmtoffset is today's offset only (it ignores daylight
        // saving in older bars), so convert with the exchange time zone instead.
        var zoneId = meta.TryGetProperty("exchangeTimezoneName", out var tz) ? tz.GetString() : null;
        return (result, longName, TimeZoneInfo.FindSystemTimeZoneById(zoneId ?? "America/New_York"));
    }

    public static DownloadResult ParseDaily(JsonElement root, DateTimeOffset now)
    {
        var (result, longName, zone) = ReadHeader(root);
        var localNow = TimeZoneInfo.ConvertTime(now, zone).DateTime;
        var lastFinalDay = DateOnly.FromDateTime(localNow);
        if (TimeOnly.FromDateTime(localNow) < DayIsFinal)
            lastFinalDay = lastFinalDay.AddDays(-1);

        // Yahoo leaves out the timestamps when there was no trading day in the period
        if (!result.TryGetProperty("timestamp", out var timestamps))
            return new DownloadResult(longName, []);
        var closes = result.GetProperty("indicators").GetProperty("quote")[0].GetProperty("close");
        if (closes.GetArrayLength() != timestamps.GetArrayLength())
            throw new InvalidDataException("timestamp and close arrays differ in length");

        var byDate = new SortedDictionary<DateOnly, decimal>();
        for (var i = 0; i < timestamps.GetArrayLength(); i++)
        {
            if (closes[i].ValueKind == JsonValueKind.Null)
                continue; // Yahoo has no price for this day (yet)
            var local = TimeZoneInfo.ConvertTime(DateTimeOffset.FromUnixTimeSeconds(timestamps[i].GetInt64()), zone);
            var date = DateOnly.FromDateTime(local.DateTime);
            if (date <= lastFinalDay)
                byDate[date] = Math.Round(closes[i].GetDecimal(), 4, MidpointRounding.AwayFromZero);
        }
        return new DownloadResult(longName, byDate.Select(p => new PriceRow(p.Key, p.Value)).ToList(), ParseDividends(result, zone));
    }

    private static List<DividendRow> ParseDividends(JsonElement result, TimeZoneInfo zone)
    {
        // "events" is missing when nothing was paid
        if (!result.TryGetProperty("events", out var events) || !events.TryGetProperty("dividends", out var dividends))
            return [];
        return dividends.EnumerateObject()
            .Select(d => new DividendRow(
                DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.FromUnixTimeSeconds(d.Value.GetProperty("date").GetInt64()), zone).DateTime),
                Math.Round(d.Value.GetProperty("amount").GetDecimal(), 6, MidpointRounding.AwayFromZero)))
            .Where(d => d.Amount > 0)
            .GroupBy(d => d.ExDate) // a regular and a special dividend on the same day are one payment
            .Select(g => new DividendRow(g.Key, g.Sum(d => d.Amount)))
            .OrderBy(d => d.ExDate)
            .ToList();
    }

    private DownloadResult Parse(string symbol, JsonElement root, DateOnly today)
    {
        var (result, longName, zone) = ReadHeader(root);
        var timestamps = result.GetProperty("timestamp");
        var indicators = result.GetProperty("indicators");
        JsonElement closes;
        if (indicators.TryGetProperty("adjclose", out var adj) && adj.GetArrayLength() > 0)
        {
            closes = adj[0].GetProperty("adjclose");
        }
        else
        {
            _log($"  {symbol}: no adjclose in response, falling back to close");
            closes = indicators.GetProperty("quote")[0].GetProperty("close");
        }

        if (closes.GetArrayLength() != timestamps.GetArrayLength())
            throw new InvalidDataException("timestamp and close arrays differ in length");

        var rows = new List<PriceRow>();
        var seen = new HashSet<DateOnly>();
        for (var i = 0; i < timestamps.GetArrayLength(); i++)
        {
            var value = closes[i];
            if (value.ValueKind == JsonValueKind.Null)
                continue;

            var local = TimeZoneInfo.ConvertTime(DateTimeOffset.FromUnixTimeSeconds(timestamps[i].GetInt64()), zone);
            var date = DateOnly.FromDateTime(local.DateTime);
            // The running week arrives as an extra bar stamped with its last trading day: snap it to its Monday
            var weekStart = date.AddDays(-(((int)date.DayOfWeek + 6) % 7));
            if (weekStart.AddDays(7) > today)
                continue; // week not complete yet
            if (!seen.Add(weekStart))
                continue;
            if (weekStart != date)
                _log($"  {symbol}: bar dated {date:yyyy-MM-dd} snapped to Monday {weekStart:yyyy-MM-dd}");

            rows.Add(new PriceRow(weekStart, Math.Round(value.GetDecimal(), 4, MidpointRounding.AwayFromZero)));
        }

        if (rows.Count == 0)
            throw new InvalidDataException("no prices in response");

        rows.Sort((a, b) => a.Date.CompareTo(b.Date));
        return new DownloadResult(longName, rows);
    }
}
