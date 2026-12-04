using MongoDB.Bson;

namespace AutoBooks.ViewModels.Admin;

public class AuditLogListViewModel
{
    public string ActionFilter { get; set; } = string.Empty;
    public string EntityTypeFilter { get; set; } = string.Empty;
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
