using MongoDB.Bson;

namespace AutoBooks.ViewModels.Discover;

public class BookCardViewModel
{
    public ObjectId Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Isbn13 { get; set; } = string.Empty;
    public List<string> Authors { get; set; } = new();
    public string CoverUrl { get; set; } = string.Empty;
    public string Genre { get; set; } = string.Empty;
    public string Language { get; set; } = string.Empty;
    public int PageCount { get; set; }

    public int AvailableCount { get; set; }
    public int TotalCopies { get; set; }
    public string BranchName { get; set; } = string.Empty;
    public string ShelfLocation { get; set; } = string.Empty;
    public double? DistanceKm { get; set; }

    public bool IsAvailable => AvailableCount > 0;
    public string Status => IsAvailable ? "Available" : "Unavailable";
}
