namespace PaperTrade.Api.Models
{
    /// <summary>
    /// A dividend credited to a live portfolio's cash. The composite key (PortfolioId, EtfId, ExDate) makes sure each
    /// one is paid only once.
    /// </summary>
    public class PortfolioDividend
    {
        public int PortfolioId { get; set; }

        public Portfolio? Portfolio { get; set; }

        public int EtfId { get; set; }

        public Etf? Etf { get; set; }

        public DateOnly ExDate { get; set; }

        /// <summary>Shares held before the ex-date.</summary>
        public decimal Quantity { get; set; }

        public decimal AmountPerShare { get; set; }

        /// <summary>Cash credited: quantity × amount per share, in cents.</summary>
        public decimal Total { get; set; }
    }
}
