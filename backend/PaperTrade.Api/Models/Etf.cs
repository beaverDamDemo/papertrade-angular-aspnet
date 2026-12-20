namespace PaperTrade.Api.Models
{
    public enum AssetClass
    {
        Equity,
        Bond,
        Commodity,
        RealEstate
    }

    /// <summary>A tradable fund. Prices are weekly adjusted closes in <see cref="Prices"/>.</summary>
    public class Etf
    {
        public int Id { get; set; }

        /// <summary>Upper-case ticker, e.g. SPY. Unique.</summary>
        public string Symbol { get; set; } = string.Empty;

        public string Name { get; set; } = string.Empty;

        public AssetClass AssetClass { get; set; }

        /// <summary>e.g. US, Developed ex-US, Emerging, Global.</summary>
        public string Region { get; set; } = string.Empty;

        /// <summary>First week with a price, kept here for quick filtering.</summary>
        public DateOnly FirstPriceDate { get; set; }

        public List<EtfPrice> Prices { get; set; } = new();
    }
}
