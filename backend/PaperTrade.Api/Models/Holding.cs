namespace PaperTrade.Api.Models
{
    /// <summary>Shares of one ETF in a portfolio. Removed when the quantity reaches 0.</summary>
    public class Holding
    {
        public int PortfolioId { get; set; }

        public Portfolio? Portfolio { get; set; }

        public int EtfId { get; set; }

        public Etf? Etf { get; set; }

        public decimal Quantity { get; set; }

        /// <summary>Average cost per share, buy fees included.</summary>
        public decimal AverageCost { get; set; }
    }
}
