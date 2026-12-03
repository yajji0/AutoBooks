using MongoDB.Bson;

namespace AutoBooks.ViewModels.Admin;

public class AddBooksViewModel
{
    public bool BulkMode { get; set; }
    public string DatasetId { get; set; } = string.Empty;
    public List<string> AvailableDatasets { get; set; } = new();

    public string Isbn { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Authors { get; set; } = string.Empty;
    public int PublishedYear { get; set; }
    public string Genre { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string Language { get; set; } = string.Empty;
    public int PageCount { get; set; }

    public int CopiesReceived { get; set; } = 1;
    public ObjectId? BranchId { get; set; }
    public string ShelfLocation { get; set; } = string.Empty;
    public List<AutoBooks.ViewModels.Account.BranchOptionViewModel> Branches { get; set; } = new();
}
