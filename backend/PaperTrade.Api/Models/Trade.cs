namespace PaperTrade.Api.Models
{
    public enum TradeSide
    {
        Buy,
        Sell
    }

    /// <summary>An executed order. Immutable once written.</summary>
    public class Trade
    {
        public int Id { get; set; }

        public int PortfolioId { get; set; }

        public Portfolio? Portfolio { get; set; }

        public int EtfId { get; set; }

        public Etf? Etf { get; set; }

        public TradeSide Side { get; set; }

        public decimal Quantity { get; set; }

        /// <summary>Price per share used.</summary>
        public decimal Price { get; set; }

        public decimal Fee { get; set; }

        /// <summary>Size of the cash change: buy = qty×price + fee, sell = qty×price − fee.</summary>
        public decimal Total { get; set; }

        /// <summary>Sells only: (price − average cost) × qty − fee.</summary>
        public decimal? RealizedPnl { get; set; }

        /// <summary>The price week used.</summary>
        public DateOnly PriceDate { get; set; }

        /// <summary>Wall-clock time of execution (UTC).</summary>
        public DateTime ExecutedAt { get; set; }
    }
}
