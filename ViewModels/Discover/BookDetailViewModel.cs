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
    public string Publisher { get; set; } = string.Empty;
    public int PublishedYear { get; set; }
    public string Isbn13 { get; set; } = string.Empty;
    public int PageCount { get; set; }
    public string Language { get; set; } = string.Empty;

    public int AvailableCount { get; set; }
    public int TotalCopies { get; set; }
    public string ShelfLocation { get; set; } = string.Empty;

    public bool IsAvailable => AvailableCount > 0;

    public string AuthorsText => string.Join(", ", Authors);

    public string AvailabilityText =>
        TotalCopies <= 0
            ? "Not in stock"
            : IsAvailable
                ? $"{AvailableCount} of {TotalCopies} available"
                : "Out of stock";
}
