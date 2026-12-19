using System.ComponentModel.DataAnnotations;
using System.Text;

namespace AspNetDemoPortalAPI.Options
{
    /// <summary>Bound from the "Jwt" config section and validated when the app starts.</summary>
    public class JwtSettings : IValidatableObject
    {
        public const string SectionName = "Jwt";

        [Required(ErrorMessage = "Jwt:SecretKey is not configured. Set it in appsettings.{Environment}.json, user-secrets, or the Jwt__SecretKey environment variable.")]
        public string SecretKey { get; set; } = string.Empty;

        [Required(ErrorMessage = "Jwt:Issuer is not configured.")]
        public string Issuer { get; set; } = string.Empty;

        [Required(ErrorMessage = "Jwt:Audience is not configured.")]
        public string Audience { get; set; } = string.Empty;

        [Range(1, 24 * 30, ErrorMessage = "Jwt:ExpiryHours must be between 1 and 720.")]
        public int ExpiryHours { get; set; } = 24;

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            if (!string.IsNullOrEmpty(SecretKey) && Encoding.UTF8.GetByteCount(SecretKey) < 32)
                yield return new ValidationResult("Jwt:SecretKey must be at least 32 bytes long for HMAC-SHA256.");
        }
    }
}
