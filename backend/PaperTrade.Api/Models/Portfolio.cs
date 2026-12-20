namespace PaperTrade.Api.Models
{
    public enum PortfolioKind
    {
        Live,
        TimeMachine
    }

    /// <summary>
    /// Cash plus holdings. Each user has exactly one Live portfolio (enforced in code, not by an index) and any
    /// number of TimeMachine portfolios, which also carry the simulated dates.
    /// </summary>
    public class Portfolio
    {
        public const string LiveName = "My portfolio";

        public int Id { get; set; }

        public int UserId { get; set; }

        public User? User { get; set; }

        public PortfolioKind Kind { get; set; }

        public string Name { get; set; } = string.Empty;

        public decimal Cash { get; set; }

        /// <summary>Copy of Trading:StartingCash when the portfolio was created.</summary>
        public decimal StartingCash { get; set; }

        /// <summary>Time machine only: first simulated week.</summary>
        public DateOnly? StartDate { get; set; }

        /// <summary>Time machine only: the "today" of the simulation.</summary>
        public DateOnly? CurrentDate { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        /// <summary>Concurrency token: set to a new Guid on every change.</summary>
        public Guid Version { get; set; } = Guid.NewGuid();

        public List<Holding> Holdings { get; set; } = new();

        public List<Trade> Trades { get; set; } = new();

        public static Portfolio CreateLive(decimal startingCash) => new()
        {
            Kind = PortfolioKind.Live,
            Name = LiveName,
            Cash = startingCash,
            StartingCash = startingCash,
            CreatedAt = DateTime.UtcNow
        };
    }
}
