namespace AutoBooks.ViewModels.Admin;

public class AddBooksViewModel
{
    public string FormToken { get; set; } = string.Empty;
    public bool RestoreArchived { get; set; }
    public string Isbn { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;

    public string Authors { get; set; } = string.Empty;
    public int? PublishedYear { get; set; }
    public string Publisher { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Genre { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string Language { get; set; } = string.Empty;
    public int? PageCount { get; set; }

    public string CoverImageUrl { get; set; } = string.Empty;
    public string LookupFoundIsbn { get; set; } = string.Empty;
    public string? ArchivedHint { get; set; }

    public int CopiesReceived { get; set; } = 1;
    public string ShelfLocation { get; set; } = string.Empty;
    public List<string> Genres { get; set; } = new();
    public List<string> Categories { get; set; } = new();
    public List<string> Languages { get; set; } = new();
}
