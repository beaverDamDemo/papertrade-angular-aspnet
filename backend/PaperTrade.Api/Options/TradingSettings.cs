using System.ComponentModel.DataAnnotations;

namespace PaperTrade.Api.Options
{
    /// <summary>Bound from the "Trading" config section and validated when the app starts.</summary>
    public class TradingSettings
    {
        public const string SectionName = "Trading";

        /// <summary>Virtual cash every new portfolio starts with (USD).</summary>
        [Range(typeof(decimal), "1", "100000000", ErrorMessage = "Trading:StartingCash must be between 1 and 100,000,000.")]
        public decimal StartingCash { get; set; } = 10000m;

        /// <summary>Flat fee charged on every buy or sell (USD).</summary>
        [Range(typeof(decimal), "0", "1000", ErrorMessage = "Trading:TradeFee must be between 0 and 1,000.")]
        public decimal TradeFee { get; set; } = 1.00m;

        /// <summary>
        /// Live portfolios are paid dividends with an ex-date from this day on. Before it, live trades used
        /// dividend-adjusted prices, so paying those dividends too would count them twice.
        /// </summary>
        public DateOnly DividendsFrom { get; set; } = new(2026, 12, 28);

        /// <summary>How many time-machine simulations a user may keep at once.</summary>
        [Range(1, 100, ErrorMessage = "Trading:MaxSimulationsPerUser must be between 1 and 100.")]
        public int MaxSimulationsPerUser { get; set; } = 5;
    }
}
