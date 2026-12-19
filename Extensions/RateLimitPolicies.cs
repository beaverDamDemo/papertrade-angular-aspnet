namespace AspNetDemoPortalAPI.Extensions
{
    public static class RateLimitPolicies
    {
        /// <summary>Login and register: limited per client IP to slow down password guessing.</summary>
        public const string Auth = "auth";
    }
}
