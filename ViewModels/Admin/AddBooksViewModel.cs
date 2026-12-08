namespace AutoBooks.ViewModels.Admin;

public class AddBooksViewModel
{
    public string Isbn { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? coverImageUrl { get; set; } = string.Empty;

    public string Authors { get; set; } = string.Empty;
    public int PublishedYear { get; set; }
    public string Publisher { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Genre { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string Language { get; set; } = string.Empty;
    public int PageCount { get; set; }

    public string CoverImageUrl { get; set; } = string.Empty;

    public int CopiesReceived { get; set; } = 1;
    public string ShelfLocation { get; set; } = string.Empty;
}
