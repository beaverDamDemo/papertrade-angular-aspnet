using PaperTrade.Api.Dto;
using PaperTrade.Api.Models;

namespace PaperTrade.Api.Services
{
    /// <summary>Pure return calculations on an ascending weekly price series. No database access.</summary>
    public static class MarketCalculator
    {
        /// <summary>Decimal places kept for returns (fractions), e.g. 0.123457.</summary>
        public const int ReturnDecimals = 6;

        /// <summary>Close of the latest week on or before <paramref name="date"/>, or null if the series starts later.</summary>
        public static decimal? PriceAtOrBefore(IReadOnlyList<PricePointDto> series, DateOnly date)
        {
            int lo = 0, hi = series.Count - 1, found = -1;
            while (lo <= hi)
            {
                var mid = (lo + hi) / 2;
                if (series[mid].Date <= date)
                {
                    found = mid;
                    lo = mid + 1;
                }
                else
                {
                    hi = mid - 1;
                }
            }
            return found < 0 ? null : series[found].Close;
        }

        /// <summary>Change from the previous week to the latest one.</summary>
        public static decimal? Change1W(IReadOnlyList<PricePointDto> series) =>
            series.Count < 2 ? null : SimpleReturn(series[^2].Close, series[^1].Close);

        /// <summary>
        /// Return over the last <paramref name="years"/> years ending at the latest week, annualized when years > 1.
        /// Null when the series does not reach back that far.
        /// </summary>
        public static decimal? AnnualizedReturn(IReadOnlyList<PricePointDto> series, int years)
        {
            if (series.Count < 2)
                return null;
            var latest = series[^1];
            var start = PriceAtOrBefore(series, latest.Date.AddYears(-years));
            if (start is not decimal startPrice || startPrice <= 0)
                return null;
            if (years == 1)
                return SimpleReturn(startPrice, latest.Close);

            var growth = (double)(latest.Close / startPrice);
            return Math.Round((decimal)(Math.Pow(growth, 1.0 / years) - 1), ReturnDecimals, MidpointRounding.AwayFromZero);
        }

        public static EtfSummaryDto BuildSummary(Etf etf, IReadOnlyList<PricePointDto> series)
        {
            var latest = series[^1];
            return new EtfSummaryDto(etf.Symbol, etf.Name, etf.AssetClass, etf.Region, latest.Close, latest.Date,
                Change1W(series), AnnualizedReturn(series, 1));
        }

        public static EtfDetailDto BuildDetail(Etf etf, IReadOnlyList<PricePointDto> series)
        {
            var s = BuildSummary(etf, series);
            return new EtfDetailDto(s.Symbol, s.Name, s.AssetClass, s.Region, s.LatestPrice, s.LatestDate, s.Change1W,
                s.Change1Y, series[0].Date, s.Change1Y, AnnualizedReturn(series, 3), AnnualizedReturn(series, 5),
                AnnualizedReturn(series, 10));
        }

        private static decimal SimpleReturn(decimal from, decimal to) =>
            Math.Round(to / from - 1, ReturnDecimals, MidpointRounding.AwayFromZero);
    }
}
