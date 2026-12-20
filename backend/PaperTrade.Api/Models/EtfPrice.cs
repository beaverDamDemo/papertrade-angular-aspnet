namespace PaperTrade.Api.Models
{
    /// <summary>One weekly price of an ETF. Composite key (EtfId, Date).</summary>
    public class EtfPrice
    {
        public int EtfId { get; set; }

        public Etf? Etf { get; set; }

        /// <summary>Monday of the price week.</summary>
        public DateOnly Date { get; set; }

        /// <summary>Adjusted close (dividends reinvested); used for every valuation.</summary>
        public decimal Close { get; set; }
    }
}
