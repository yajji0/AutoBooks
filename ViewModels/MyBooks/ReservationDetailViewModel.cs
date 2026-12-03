using MongoDB.Bson;

namespace AutoBooks.ViewModels.MyBooks;

public class ReservationDetailViewModel
{
    public ObjectId Id { get; set; }
    public ObjectId BookId { get; set; }
    public ObjectId BranchId { get; set; }

    public string Title { get; set; } = string.Empty;
    public string Subtitle { get; set; } = string.Empty;
    public List<string> Authors { get; set; } = new();
    public string CoverUrl { get; set; } = string.Empty;
    public string Isbn13 { get; set; } = string.Empty;

    public string BranchName { get; set; } = string.Empty;
    public string BranchAddress { get; set; } = string.Empty;
    public string BranchPhone { get; set; } = string.Empty;
    public string ShelfLocation { get; set; } = string.Empty;

    public string Status { get; set; } = "pending";
    public DateTime ReservedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
    public DateTime? PickedUpAt { get; set; }
    public DateTime? CancelledAt { get; set; }
    public string? CancelReason { get; set; }

    public int QueuePosition { get; set; }
    public int TotalCopies { get; set; }
    public int AvailableCount { get; set; }

    public bool IsReady => Status == "ready";
    public bool IsPickedUp => PickedUpAt.HasValue;
    public bool IsCancelled => CancelledAt.HasValue;
    public bool IsExpired => !IsPickedUp && !IsCancelled && ExpiresAt < DateTime.UtcNow;
    public bool IsOpen => !IsPickedUp && !IsCancelled && !IsExpired;
    public bool CanCancel => IsOpen;
    public int HoursUntilExpiry => IsOpen ? (int)Math.Ceiling((ExpiresAt - DateTime.UtcNow).TotalHours) : 0;
    public string AuthorsDisplay => string.Join(", ", Authors);
}
