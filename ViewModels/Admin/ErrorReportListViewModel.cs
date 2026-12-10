using MongoDB.Bson;

namespace AutoBooks.ViewModels.Admin;

public class ErrorReportListViewModel
{
    public string StatusFilter { get; set; } = string.Empty;
    public string SeverityFilter { get; set; } = string.Empty;
    public string Show { get; set; } = "active";

    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
    public int TotalCount { get; set; }

    public int TotalPages => PageSize <= 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);
    public bool HasPrevious => Page > 1;
    public bool HasNext => Page < TotalPages;
    public int FirstIndex => TotalCount == 0 ? 0 : (Page - 1) * PageSize + 1;
    public int LastIndex => Math.Min(Page * PageSize, TotalCount);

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
    public string? ResolvedBy { get; set; }
    public string RowFormToken { get; set; } = string.Empty;
    public bool IsArchived { get; set; }
    public string? ArchiveReason { get; set; }
}

public class ErrorReportDetailsViewModel
{
    public string FormToken { get; set; } = string.Empty;
    public ObjectId Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Severity { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string ReporterName { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime? ResolvedAt { get; set; }
    public string? ResolvedBy { get; set; }
    public string? ResolutionNotes { get; set; }
    public bool IsArchived { get; set; }
    public string? ArchiveReason { get; set; }
}
