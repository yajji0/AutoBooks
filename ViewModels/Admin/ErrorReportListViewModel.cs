using MongoDB.Bson;

namespace AutoBooks.ViewModels.Admin;

public class ErrorReportListViewModel
{
    public string StatusFilter { get; set; } = string.Empty;
    public string SeverityFilter { get; set; } = string.Empty;
    public List<ErrorReportRowViewModel> Reports { get; set; } = new();
}

public class ErrorReportRowViewModel
{
    public ObjectId Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string DescriptionPreview { get; set; } = string.Empty;
    public string Severity { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string ReporterName { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime? ResolvedAt { get; set; }
}

public class ErrorReportDetailsViewModel
{
    public ObjectId Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Severity { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string ReporterName { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime? ResolvedAt { get; set; }
    public string? ResolutionNotes { get; set; }
}
