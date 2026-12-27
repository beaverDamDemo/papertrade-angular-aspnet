namespace PaperTrade.Api.Models
{
    /// <summary>
    /// One daily price of an ETF, used only by the live portfolio and market. The time machine and the strategy
    /// simulator use the long weekly history in <see cref="EtfPrice"/>. Composite key (EtfId, Date).
    /// </summary>
    public class EtfDailyPrice
    {
        public int EtfId { get; set; }

        public Etf? Etf { get; set; }

        /// <summary>Trading day at the exchange.</summary>
        public DateOnly Date { get; set; }

        /// <summary>The real closing price of that day (not adjusted for dividends).</summary>
        public decimal Close { get; set; }
    }
}
