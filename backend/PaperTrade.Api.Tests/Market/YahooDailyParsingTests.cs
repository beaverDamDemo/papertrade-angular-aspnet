using System.Text.Json;
using PaperTrade.PriceImporter;

namespace PaperTrade.Api.Tests.Market;

/// <summary>Daily bars from a made-up Yahoo response for Dec 21 to 23, 2026 (New York, UTC-5).</summary>
public class YahooDailyParsingTests
{
    private static DownloadResult Parse(DateTimeOffset now, string closes = "10.12345,null,12", string currency = "USD", string events = "")
    {
        long Open(int day) => new DateTimeOffset(2026, 12, day, 14, 30, 0, TimeSpan.Zero).ToUnixTimeSeconds();
        using var json = JsonDocument.Parse(
            $$$"""{"chart":{"result":[{"meta":{"currency":"{{{currency}}}","exchangeTimezoneName":"America/New_York"},"timestamp":[{{{Open(21)}}},{{{Open(22)}}},{{{Open(23)}}}],{{{events}}}"indicators":{"quote":[{"close":[{{{closes}}}]}]}}]}}""");
        return YahooDownloader.ParseDaily(json.RootElement, now);
    }

    [Fact]
    public void Keeps_finished_days_and_skips_days_without_a_price()
    {
        var rows = Parse(new DateTimeOffset(2026, 12, 24, 3, 0, 0, TimeSpan.Zero)).Rows; // Dec 23, 22:00 in New York

        Assert.Equal([new PriceRow(new DateOnly(2026, 12, 21), 10.1235m), new PriceRow(new DateOnly(2026, 12, 23), 12m)], rows);
    }

    [Fact]
    public void Leaves_out_the_running_day() =>
        Assert.Equal(new DateOnly(2026, 12, 21),
            Parse(new DateTimeOffset(2026, 12, 23, 18, 0, 0, TimeSpan.Zero)).Rows[^1].Date); // 13:00 in New York

    [Fact]
    public void Reads_dividends_by_ex_date_and_none_when_there_are_no_events()
    {
        var now = new DateTimeOffset(2026, 12, 24, 3, 0, 0, TimeSpan.Zero);
        var ex = new DateTimeOffset(2026, 12, 22, 14, 30, 0, TimeSpan.Zero).ToUnixTimeSeconds();

        var paid = Parse(now, events: "\"events\":{\"dividends\":{\"1\":{\"amount\":2.337,\"date\":" + ex + "}}},").Dividends;

        Assert.Equal([new DividendRow(new DateOnly(2026, 12, 22), 2.337m)], paid);
        Assert.Empty(Parse(now).Dividends!);
    }

    [Fact]
    public void Rejects_other_currencies() =>
        Assert.Throws<InvalidDataException>(() => Parse(DateTimeOffset.UnixEpoch, currency: "GBp"));
}
