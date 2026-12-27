namespace PaperTrade.Api.Models
{
    /// <summary>A dividend an ETF paid out. Composite key (EtfId, ExDate).</summary>
    public class EtfDividend
    {
        public int EtfId { get; set; }

        public Etf? Etf { get; set; }

        /// <summary>First trading day without the right to the dividend: only shares held before it are paid.</summary>
        public DateOnly ExDate { get; set; }

        /// <summary>USD per share, before tax.</summary>
        public decimal AmountPerShare { get; set; }
    }
}
