namespace PaperTrade.Api.Extensions
{
    public static class RateLimitPolicies
    {
        /// <summary>Login and register: limited per client IP to slow down password guessing.</summary>
        public const string Auth = "auth";

        /// <summary>Strategy backtests: limited per signed-in user, since each run replays years of prices.</summary>
        public const string Backtest = "backtest";

        /// <summary>Admin price refresh: once per 10 minutes for the whole app (it calls Yahoo for every ETF).</summary>
        public const string PriceRefresh = "price-refresh";
    }
}
