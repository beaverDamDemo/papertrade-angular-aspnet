using System.Security.Claims;

namespace AspNetDemoPortalAPI.Extensions
{
    public static class ClaimsPrincipalExtensions
    {
        public const string UserIdClaim = "UserId";

        /// <summary>
        /// Returns the id of the authenticated user, or null if the token has no valid UserId claim.
        /// </summary>
        public static int? GetUserId(this ClaimsPrincipal user)
        {
            var value = user.FindFirst(UserIdClaim)?.Value;
            return int.TryParse(value, out var id) ? id : null;
        }
    }
}
