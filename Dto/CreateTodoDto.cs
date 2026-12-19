using System.ComponentModel.DataAnnotations;

namespace AspNetDemoPortalAPI.Dto
{
    public class CreateTodoDto
    {
        [Required(ErrorMessage = "Name is required.")]
        [MaxLength(200, ErrorMessage = "Name can be at most 200 characters.")]
        public string Name { get; set; } = string.Empty;

        [MaxLength(2000, ErrorMessage = "Description can be at most 2000 characters.")]
        public string? Description { get; set; }
    }
}
