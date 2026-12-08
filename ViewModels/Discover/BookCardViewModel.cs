using MongoDB.Bson;

namespace AutoBooks.ViewModels.Discover;

public class BookCardViewModel
{
    public ObjectId Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public List<string> Authors { get; set; } = new();
    public string CoverUrl { get; set; } = string.Empty;
    public string Genre { get; set; } = string.Empty;
    public int PublishedYear { get; set; }
    public int AvailableCount { get; set; }
    public int TotalCopies { get; set; }

    public bool IsAvailable => AvailableCount > 0;

    public string AuthorsText => string.Join(", ", Authors);

    public string AvailabilityText =>
        TotalCopies <= 0
            ? "Not in stock"
            : IsAvailable
                ? $"{AvailableCount} of {TotalCopies} available"
                : "Out of stock";
}
