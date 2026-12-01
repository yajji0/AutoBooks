using MongoDB.Bson;

namespace AutoBooks.ViewModels.Discover;

public class BookSearchViewModel
{
    public string Query { get; set; } = string.Empty;
    public string AuthorFilter { get; set; } = string.Empty;
    public string GenreFilter { get; set; } = string.Empty;
    public string LanguageFilter { get; set; } = string.Empty;
    public string BranchId { get; set; } = string.Empty;
    public string Sort { get; set; } = "relevance";

    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
    public int TotalResults { get; set; }

    public int TotalPages => PageSize <= 0 ? 0 : (int)Math.Ceiling(TotalResults / (double)PageSize);
    public bool HasPrevious => Page > 1;
    public bool HasNext => Page < TotalPages;

    public List<string> AvailableGenres { get; set; } = new();
    public List<string> AvailableLanguages { get; set; } = new();
    public List<BranchOption> AvailableBranches { get; set; } = new();

    public List<BookCardViewModel> SearchResults { get; set; } = new();
}

public class BranchOption
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
}