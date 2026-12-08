namespace AutoBooks.ViewModels.Discover;

public class BookSearchViewModel
{
    public string Query { get; set; } = string.Empty;
    public string Author { get; set; } = string.Empty;
    public string Genre { get; set; } = string.Empty;
    public string Language { get; set; } = string.Empty;
    public string Sort { get; set; } = "title-az";

    public List<string> AvailableGenres { get; set; } = new();
    public List<string> AvailableLanguages { get; set; } = new();

    public bool HasFilters =>
        !string.IsNullOrEmpty(Query) ||
        !string.IsNullOrEmpty(Author) ||
        !string.IsNullOrEmpty(Genre) ||
        !string.IsNullOrEmpty(Language);

    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 12;
    public int TotalCount { get; set; }

    public int TotalPages => PageSize <= 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);
    public bool HasPrevious => Page > 1;
    public bool HasNext => Page < TotalPages;
    public int FirstIndex => TotalCount == 0 ? 0 : (Page - 1) * PageSize + 1;
    public int LastIndex => Math.Min(Page * PageSize, TotalCount);

    public List<BookCardViewModel> Results { get; set; } = new();
}
