using System.ComponentModel.DataAnnotations;

namespace AutoBooks.ViewModels.Admin;

public class ErrorReportCreateViewModel
{
    [Required(ErrorMessage = "Enter a short title.")]
    public string Title { get; set; } = string.Empty;

    [Required(ErrorMessage = "Describe what happened.")]
    public string Description { get; set; } = string.Empty;
    public string Severity { get; set; } = "medium";
}
