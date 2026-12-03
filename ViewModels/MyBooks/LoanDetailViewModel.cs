using MongoDB.Bson;

namespace AutoBooks.ViewModels.MyBooks;

public class LoanDetailViewModel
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

    public DateTime CheckedOutAt { get; set; }
    public DateTime DueAt { get; set; }
    public DateTime? ReturnedAt { get; set; }
    public string Status { get; set; } = "active";
    public int RenewalCount { get; set; }
    public int MaxRenewals { get; set; }
    public decimal? FineAmount { get; set; }
    public bool IsReturned => ReturnedAt.HasValue;
    public bool IsOverdue => !IsReturned && DueAt < DateTime.UtcNow;
    public int DaysRemaining => IsReturned ? 0 : (int)Math.Ceiling((DueAt - DateTime.UtcNow).TotalDays);
    public int RenewalsLeft => Math.Max(0, MaxRenewals - RenewalCount);
    public bool CanRenew => !IsReturned && !IsOverdue && RenewalsLeft > 0;
    public string AuthorsDisplay => string.Join(", ", Authors);
}
