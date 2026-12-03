using MongoDB.Bson;

namespace AutoBooks.ViewModels.Admin;

public class InventoryListViewModel
{
    public string Search { get; set; } = string.Empty;
    public string StatusFilter { get; set; } = string.Empty;
    public ObjectId? BranchId { get; set; }
    public string BranchName { get; set; } = string.Empty;

    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
    public int TotalCount { get; set; }

    public int TotalPages => PageSize <= 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);
    public bool HasPrevious => Page > 1;
    public bool HasNext => Page < TotalPages;

    public List<InventoryRowViewModel> Rows { get; set; } = new();
}

public class InventoryRowViewModel
{
    public ObjectId BookId { get; set; }
    public string Title { get; set; } = string.Empty;
    public List<string> Authors { get; set; } = new();
    public string Isbn13 { get; set; } = string.Empty;
    public string Genre { get; set; } = string.Empty;
    public string ShelfLocation { get; set; } = string.Empty;

    public int AvailableCount { get; set; }
    public int ReservedCount { get; set; }
    public int TotalCopies { get; set; }

    public string Status => AvailableCount > 0 ? "Available" : ReservedCount > 0 ? "Reserved" : "Taken";
}
