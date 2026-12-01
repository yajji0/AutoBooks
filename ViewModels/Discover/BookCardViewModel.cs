using MongoDB.Bson;

namespace AutoBooks.ViewModels.Discover;
public class BookCardViewModel
{
    public ObjectId Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string ISBN { get; set; } = string.Empty;
    public List<string> Authors { get; set; } = new();
    public string Genre { get; set; } = string.Empty;
    public string Language { get; set; } = string.Empty;
    public int Pages { get; set; }
    public decimal Price { get; set; }
    public string Status { get; set; } = "Available";
    public string BranchName { get; set; } = string.Empty;
    public double DistanceKm { get; set; }
    public string ShelfLocation { get; set; } = string.Empty;
}
