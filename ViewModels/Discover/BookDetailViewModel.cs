using MongoDB.Bson;

namespace AutoBooks.ViewModels.Discover;

public class BookDetailViewModel
{
    public ObjectId Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Subtitle { get; set; } = string.Empty;
    public List<string> Authors { get; set; } = new();
    public string Description { get; set; } = string.Empty;
    public string CoverUrl { get; set; } = string.Empty;
    public string Genre { get; set; } = string.Empty;
    public List<string> Categories { get; set; } = new();
    public string Publisher { get; set; } = string.Empty;
    public int PublishedYear { get; set; }
    public string Edition { get; set; } = string.Empty;
    public string Isbn13 { get; set; } = string.Empty;
    public string Isbn10 { get; set; } = string.Empty;
    public int PageCount { get; set; }
    public string Language { get; set; } = string.Empty;

    public List<BranchAvailability> Branches { get; set; } = new();

    public int QueueLength { get; set; }
    public bool HasActiveLoan { get; set; }
    public bool HasReservation { get; set; }

    public int TotalAvailable => Branches.Sum(b => b.AvailableCount);
    public bool CanReserve => TotalAvailable > 0 && !HasActiveLoan && !HasReservation;
}

public class BranchAvailability
{
    public ObjectId BranchId { get; set; }
    public string BranchName { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string ShelfLocation { get; set; } = string.Empty;
    public int TotalCopies { get; set; }
    public int AvailableCount { get; set; }
    public double? DistanceKm { get; set; }
    public bool IsOpenNow { get; set; }
}