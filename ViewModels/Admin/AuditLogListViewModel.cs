using MongoDB.Bson;

namespace AutoBooks.ViewModels.Admin;

public class AuditLogListViewModel
{
    public string ActionFilter { get; set; } = string.Empty;
    public string EntityTypeFilter { get; set; } = string.Empty;
    public List<string> Actions { get; set; } = new();
    public List<string> Entities { get; set; } = new();

    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
    public int TotalCount { get; set; }

    public int TotalPages => PageSize <= 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);
    public bool HasPrevious => Page > 1;
    public bool HasNext => Page < TotalPages;
    public int FirstIndex => TotalCount == 0 ? 0 : (Page - 1) * PageSize + 1;
    public int LastIndex => Math.Min(Page * PageSize, TotalCount);

    public List<AuditRowViewModel> Logs { get; set; } = new();
}

public class AuditRowViewModel
{
    public ObjectId Id { get; set; }
    public string ActorName { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public string EntityType { get; set; } = string.Empty;
    public string Details { get; set; } = string.Empty;
    public string? IpAddress { get; set; }
    public DateTime CreatedAt { get; set; }
}
