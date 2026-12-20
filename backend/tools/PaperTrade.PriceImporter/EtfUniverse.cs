namespace PaperTrade.PriceImporter;

public record EtfSeed(string Symbol, string Name, string AssetClass, string Region);

/// <summary>The 17 ETFs PaperTrade offers (AGENT_SPEC.md section 8.1), all with weekly history before 2008.</summary>
public static class EtfUniverse
{
    public static readonly IReadOnlyList<EtfSeed> Funds =
    [
        new("SPY", "SPDR S&P 500 ETF Trust", "Equity", "US"),
        new("DIA", "SPDR Dow Jones Industrial Average ETF Trust", "Equity", "US"),
        new("QQQ", "Invesco QQQ Trust", "Equity", "US"),
        new("IWM", "iShares Russell 2000 ETF", "Equity", "US"),
        new("VTI", "Vanguard Total Stock Market ETF", "Equity", "US"),
        new("XLK", "Technology Select Sector SPDR Fund", "Equity", "US"),
        new("XLF", "Financial Select Sector SPDR Fund", "Equity", "US"),
        new("XLE", "Energy Select Sector SPDR Fund", "Equity", "US"),
        new("EFA", "iShares MSCI EAFE ETF", "Equity", "Developed ex-US"),
        new("EEM", "iShares MSCI Emerging Markets ETF", "Equity", "Emerging"),
        new("VWO", "Vanguard FTSE Emerging Markets ETF", "Equity", "Emerging"),
        new("AGG", "iShares Core US Aggregate Bond ETF", "Bond", "US"),
        new("TLT", "iShares 20+ Year Treasury Bond ETF", "Bond", "US"),
        new("LQD", "iShares iBoxx $ Investment Grade Corporate Bond ETF", "Bond", "US"),
        new("SHY", "iShares 1-3 Year Treasury Bond ETF", "Bond", "US"),
        new("GLD", "SPDR Gold Shares", "Commodity", "Global"),
        new("VNQ", "Vanguard Real Estate ETF", "RealEstate", "US"),
    ];
}
