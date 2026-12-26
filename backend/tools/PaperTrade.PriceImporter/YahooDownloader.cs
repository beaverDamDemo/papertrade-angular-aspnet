using System.Text.Json;

namespace PaperTrade.PriceImporter;

public record PriceRow(DateOnly Date, decimal Close);

public record DownloadResult(string? LongName, IReadOnlyList<PriceRow> Rows);

/// <summary>Weekly adjusted closes from the Yahoo Finance chart API, one symbol per call.</summary>
public class YahooDownloader
{
    // 2000-01-03, a Monday. Yahoo aligns weekly bars to the weekday of period1, so it must be a Monday.
    private const long Period1 = 946857600;
    private const int MaxAttempts = 3;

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
    public async Task<DownloadResult?> DownloadAsync(string symbol, DateOnly today)
    {
        var period2 = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var url = $"https://query1.finance.yahoo.com/v8/finance/chart/{Uri.EscapeDataString(YahooSymbol(symbol))}" +
                  $"?interval=1wk&period1={Period1}&period2={period2}&events=div,split";

        for (var attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            try
            {
                using var response = await _http.GetAsync(url);
                response.EnsureSuccessStatusCode();
                await using var stream = await response.Content.ReadAsStreamAsync();
                using var json = await JsonDocument.ParseAsync(stream);
                return Parse(symbol, json.RootElement, today);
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

    private DownloadResult Parse(string symbol, JsonElement root, DateOnly today)
    {
        var result = root.GetProperty("chart").GetProperty("result")[0];
        var meta = result.GetProperty("meta");
        var longName = meta.TryGetProperty("longName", out var ln) ? ln.GetString() : null;

        // Portfolios are in US dollars and nothing converts currencies
        var currency = meta.TryGetProperty("currency", out var cur) ? cur.GetString() : null;
        if (currency != "USD")
            throw new InvalidDataException($"prices are in {currency ?? "an unknown currency"}, expected USD");

        // Bars are stamped at midnight exchange time. meta.gmtoffset is today's offset only (it ignores daylight
        // saving in older weeks), so convert with the exchange time zone instead.
        var zoneId = meta.TryGetProperty("exchangeTimezoneName", out var tz) ? tz.GetString() : null;
        var zone = TimeZoneInfo.FindSystemTimeZoneById(zoneId ?? "America/New_York");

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
