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

    public List<BookCardViewModel> Results { get; set; } = new();
}
