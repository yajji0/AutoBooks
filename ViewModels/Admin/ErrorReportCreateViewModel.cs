namespace AutoBooks.ViewModels.Admin;

public class ErrorReportCreateViewModel
{
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Severity { get; set; } = "medium";
}
