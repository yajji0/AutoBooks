using MongoDB.Bson;

namespace AutoBooks.ViewModels.Discover;
public class BookSearchViewModel
{
    public string Query { get; set; }
    public string AuthorFilter { get; set; }
    public string GenreFilter { get; set; }
    public string LanguageFilter { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
    public List<string> AvailableGenres { get; set; } = new();
    public List<string> AvailableLanguages { get; set; } = new();
    public List<BookSummary> SearchResults { get; set; } = new();
}
public class BookSummary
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
}
