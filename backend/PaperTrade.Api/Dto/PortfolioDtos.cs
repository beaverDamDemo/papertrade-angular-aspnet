using System.ComponentModel.DataAnnotations;
using PaperTrade.Api.Models;

namespace PaperTrade.Api.Dto
{
    /// <summary>A position valued at the portfolio's valuation date. Percent and weight are fractions.</summary>
    public record HoldingDto(
        string Symbol,
        string Name,
        decimal Quantity,
        decimal AverageCost,
        decimal Price,
        decimal MarketValue,
        decimal UnrealizedPnl,
        decimal UnrealizedPnlPercent,
        decimal Weight);

    /// <summary>
    /// A portfolio valued at <see cref="ValuationDate"/> (null only when the database has no prices).
    /// TotalReturn is a fraction of StartingCash. TradeFee is the current flat fee per order, for previews.
    /// Dividends is the cash received so far (live only; time machine prices include reinvested dividends).
    /// </summary>
    public record PortfolioDto(
        int Id,
        PortfolioKind Kind,
        string Name,
        decimal Cash,
        decimal StartingCash,
        decimal HoldingsValue,
        decimal TotalValue,
        decimal TotalReturn,
        decimal UnrealizedPnl,
        decimal RealizedPnl,
        decimal Dividends,
        DateOnly? ValuationDate,
        decimal TradeFee,
        IReadOnlyList<HoldingDto> Holdings);

    /// <summary>An order: exactly one of Quantity (shares) or Amount (USD).</summary>
    public record TradeRequestDto
    {
        [Required(ErrorMessage = "Choose an ETF.")]
        [StringLength(10, ErrorMessage = "Symbol can be at most 10 characters.")]
        public string Symbol { get; init; } = string.Empty;

        [Required(ErrorMessage = "Choose Buy or Sell.")]
        public TradeSide? Side { get; init; }

        [Range(typeof(decimal), "0.000001", "1000000000", ErrorMessage = "Quantity must be greater than 0.")]
        public decimal? Quantity { get; init; }

        [Range(typeof(decimal), "0.01", "1000000000", ErrorMessage = "Amount must be greater than 0.")]
        public decimal? Amount { get; init; }
    }

    public record TradeDto(
        int Id,
        string Symbol,
        string Name,
        TradeSide Side,
        decimal Quantity,
        decimal Price,
        decimal Fee,
        decimal Total,
        decimal? RealizedPnl,
        DateOnly PriceDate,
        DateTime ExecutedAt);

    /// <summary>A dividend credited to the cash of a live portfolio, for the shares held before ExDate.</summary>
    public record DividendDto(string Symbol, string Name, DateOnly ExDate, decimal Quantity, decimal AmountPerShare, decimal Total);

    public record TradeResultDto(TradeDto Trade, PortfolioDto Portfolio);

    public record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);

    /// <summary>
    /// One week of portfolio history: Value = Cash + market value of holdings; Invested = cost basis of the
    /// holdings (quantity × average cost, buy fees included).
    /// </summary>
    public record ValuePointDto(DateOnly Date, decimal Value, decimal Cash, decimal Invested);
}
