using PaperTrade.Api.Dto;
using PaperTrade.Api.Models;

namespace PaperTrade.Api.Services.Prices
{
    /// <summary>
    /// Weekly prices are dividend-adjusted: every new dividend lowers all earlier ones a little. This brings stored
    /// weeks in line with a fresh download, so that returns across old and new weeks include the dividend.
    /// </summary>
    public static class WeeklyPriceAdjuster
    {
        /// <summary>Smaller differences are rounding.</summary>
        private const decimal Tolerance = 0.0002m;

        // A dividend only lowers earlier prices, and a few missed ones not by much. Anything else (a fund split, prices
        // without dividends, shifted weeks) must not overwrite the history.
        private const decimal LowestRatio = 0.8m;
        private const decimal HighestRatio = 1.02m;

        /// <summary>
        /// Updates <paramref name="stored"/>, or changes nothing and returns false when the download does not cover
        /// every stored week or differs too much to be explained by dividends.
        /// </summary>
        public static bool TryAdjust(IReadOnlyCollection<EtfPrice> stored, IEnumerable<PricePointDto> downloaded)
        {
            var closes = downloaded.ToDictionary(p => p.Date, p => p.Close);
            var changes = new List<(EtfPrice Week, decimal Close)>();
            foreach (var week in stored)
            {
                if (week.Close <= 0 || !closes.TryGetValue(week.Date, out var close))
                    return false;
                var ratio = close / week.Close;
                if (ratio is < LowestRatio or > HighestRatio)
                    return false;
                if (Math.Abs(ratio - 1) > Tolerance)
                    changes.Add((week, close));
            }

            foreach (var (week, close) in changes)
                week.Close = close;
            return true;
        }
    }
}
