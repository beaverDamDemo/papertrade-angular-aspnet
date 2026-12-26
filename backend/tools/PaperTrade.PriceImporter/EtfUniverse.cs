namespace PaperTrade.PriceImporter;

public record EtfSeed(string Symbol, string Name, string AssetClass, string Region);

/// <summary>The 44 ETFs PaperTrade offers (AGENT_SPEC.md section 8.1). The 32 US funds all have history before 2008.</summary>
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
        new("XLV", "Health Care Select Sector SPDR Fund", "Equity", "US"),
        new("XLP", "Consumer Staples Select Sector SPDR Fund", "Equity", "US"),
        new("XLU", "Utilities Select Sector SPDR Fund", "Equity", "US"),
        new("XLI", "Industrial Select Sector SPDR Fund", "Equity", "US"),
        new("XLY", "Consumer Discretionary Select Sector SPDR Fund", "Equity", "US"),
        new("VUG", "Vanguard Growth ETF", "Equity", "US"),
        new("VTV", "Vanguard Value ETF", "Equity", "US"),
        new("VIG", "Vanguard Dividend Appreciation ETF", "Equity", "US"),
        new("VGK", "Vanguard FTSE Europe ETF", "Equity", "Europe"),
        new("EWJ", "iShares MSCI Japan ETF", "Equity", "Japan"),
        new("IEF", "iShares 7-10 Year Treasury Bond ETF", "Bond", "US"),
        new("TIP", "iShares TIPS Bond ETF", "Bond", "US"),
        new("HYG", "iShares iBoxx $ High Yield Corporate Bond ETF", "Bond", "US"),
        new("SLV", "iShares Silver Trust", "Commodity", "Global"),
        new("DBC", "Invesco DB Commodity Index Tracking Fund", "Commodity", "Global"),

        // Funds for EU investors (UCITS), US-dollar lines in London; most started after 2008
        new("CSPX", "iShares Core S&P 500 UCITS ETF USD (Acc)", "Equity", "US"),
        new("CNDX", "iShares NASDAQ 100 UCITS ETF USD (Acc)", "Equity", "US"),
        new("IUIT", "iShares S&P 500 Information Technology Sector UCITS ETF USD (Acc)", "Equity", "US"),
        new("IWDA", "iShares Core MSCI World UCITS ETF USD (Acc)", "Equity", "Developed"),
        new("VWRA", "Vanguard FTSE All-World UCITS ETF USD Accumulation", "Equity", "Global"),
        new("VHYD", "Vanguard FTSE All-World High Dividend Yield UCITS ETF USD Distributing", "Equity", "Global"),
        new("WSML", "iShares MSCI World Small Cap UCITS ETF USD (Acc)", "Equity", "Developed"),
        new("VEUD", "Vanguard FTSE Developed Europe UCITS ETF", "Equity", "Europe"),
        new("EIMI", "iShares Core MSCI EM IMI UCITS ETF USD (Acc)", "Equity", "Emerging"),
        new("AGGU", "iShares Core Global Aggregate Bond UCITS ETF USD Hedged (Acc)", "Bond", "Global"),
        new("IBTA", "iShares $ Treasury Bond 1-3yr UCITS ETF USD (Acc)", "Bond", "US"),
        new("IGLN", "iShares Physical Gold ETC", "Commodity", "Global"),
    ];
}
