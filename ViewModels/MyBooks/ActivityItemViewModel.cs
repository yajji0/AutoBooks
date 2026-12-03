namespace AutoBooks.ViewModels.MyBooks;

public class ActivityItemViewModel
{
    public string Type { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public DateTime OccurredAt { get; set; }
    public DateTime? DueAt { get; set; }
    public string LinkUrl { get; set; } = string.Empty;

    public bool IsOverdue => DueAt.HasValue && DueAt.Value < DateTime.UtcNow;
}
