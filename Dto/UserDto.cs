using System.ComponentModel.DataAnnotations;

namespace AspNetDemoPortalAPI.Dto
{
    public class UserDto
    {
        [Required(ErrorMessage = "Please enter your email.")]
        [EmailAddress(ErrorMessage = "That doesn't look like a valid email.")]
        [MaxLength(256)]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Password is required.")]
        [MinLength(6, ErrorMessage = "Password must be at least 6 characters.")]
        [MaxLength(256)]
        public string Password { get; set; } = string.Empty;
    }
}
