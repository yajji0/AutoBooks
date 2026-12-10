using System.ComponentModel.DataAnnotations;

namespace AutoBooks.ViewModels.Admin;

public class ErrorReportCreateViewModel
{
    public string FormToken { get; set; } = string.Empty;
    [Required(ErrorMessage = "Enter a short title.")]
    [StringLength(120, MinimumLength = 3, ErrorMessage = "Title must be 3 to 120 characters.")]
    public string Title { get; set; } = string.Empty;

    [Required(ErrorMessage = "Describe what happened.")]
    [StringLength(2000, MinimumLength = 10, ErrorMessage = "Description must be 10 to 2000 characters.")]
    public string Description { get; set; } = string.Empty;
    public string Severity { get; set; } = "medium";
}
