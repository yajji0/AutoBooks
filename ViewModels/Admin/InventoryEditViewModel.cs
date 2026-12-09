using MongoDB.Bson;

namespace AutoBooks.ViewModels.Admin;

public class InventoryEditViewModel
{
    public ObjectId InventoryId { get; set; }
    public ObjectId BookId { get; set; }

    public string Title { get; set; } = string.Empty;
    public string Authors { get; set; } = string.Empty;
    public string Isbn13 { get; set; } = string.Empty;
    public string Genre { get; set; } = string.Empty;
    public string Language { get; set; } = string.Empty;
    public int PageCount { get; set; }

    public int TotalCopies { get; set; }
    public int AvailableCount { get; set; }
    public int OnLoanCount { get; set; }
    public int MinimumStockLevel { get; set; }
    public string ShelfLocation { get; set; } = string.Empty;
    public string? ReturnUrl { get; set; }
}
