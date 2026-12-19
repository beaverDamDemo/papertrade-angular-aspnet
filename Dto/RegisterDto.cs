using System.ComponentModel.DataAnnotations;

namespace AspNetDemoPortalAPI.Dto
{
    public class RegisterDto
    {
        [Required(ErrorMessage = "Please enter your email.")]
        [EmailAddress(ErrorMessage = "That doesn't look like a valid email.")]
        [MaxLength(256, ErrorMessage = "Email can be at most 256 characters.")]
        public string Email { get; set; } = string.Empty;

        // BCrypt only uses the first 72 bytes of a password, so longer ones are rejected
        [Required(ErrorMessage = "Password is required.")]
        [MinLength(6, ErrorMessage = "Password must be at least 6 characters.")]
        [MaxLength(72, ErrorMessage = "Password can be at most 72 characters.")]
        public string Password { get; set; } = string.Empty;

        [Required(ErrorMessage = "Please confirm your password.")]
        [Compare("Password", ErrorMessage = "Passwords do not match.")]
        public string ConfirmPassword { get; set; } = string.Empty;

        [Required(ErrorMessage = "Username is required.")]
        [MinLength(3, ErrorMessage = "Username must be at least 3 characters.")]
        [MaxLength(50, ErrorMessage = "Username can be at most 50 characters.")]
        public string Username { get; set; } = string.Empty;
    }
}
