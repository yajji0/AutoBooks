using AutoBooks.Services;
using MongoDB.Bson;

namespace AutoBooks.ViewModels.Admin;

public class InventoryListViewModel
{
    public string Search { get; set; } = string.Empty;
    public string AvailabilityFilter { get; set; } = InventoryAvailability.All;
    public string Show { get; set; } = "active";

    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
    public int TotalCount { get; set; }

    public int TotalPages => PageSize <= 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);
    public bool HasPrevious => Page > 1;
    public bool HasNext => Page < TotalPages;
    public int FirstIndex => TotalCount == 0 ? 0 : (Page - 1) * PageSize + 1;
    public int LastIndex => Math.Min(Page * PageSize, TotalCount);

    public List<InventoryRowViewModel> Rows { get; set; } = new();
}

public class InventoryRowViewModel
{
    public ObjectId InventoryId { get; set; }
    public ObjectId BookId { get; set; }
    public string Title { get; set; } = string.Empty;
    public List<string> Authors { get; set; } = new();
    public string Isbn13 { get; set; } = string.Empty;
    public string Genre { get; set; } = string.Empty;
    public string ShelfLocation { get; set; } = string.Empty;
    public bool IsArchived { get; set; }
    public string? ArchiveReason { get; set; }
    public string FormToken { get; set; } = string.Empty;

    public int AvailableCount { get; set; }
    public int OnLoanCount { get; set; }
    public int TotalCopies { get; set; }
    public int MinimumStockLevel { get; set; }

    public string Status => AvailableCount > 0 ? "Available" : "Out of stock";
    public bool LowStock => InventoryAvailability.Matches(InventoryAvailability.Low, AvailableCount, OnLoanCount, MinimumStockLevel);
}

public class InventoryArchiveViewModel
{
    public ObjectId InventoryId { get; set; }
    public ObjectId BookId { get; set; }
    public string Title { get; set; } = string.Empty;
    public List<string> Authors { get; set; } = new();
    public string Isbn13 { get; set; } = string.Empty;
    public string ShelfLocation { get; set; } = string.Empty;
    public int TotalCopies { get; set; }
    public int OnLoanCount { get; set; }
    public long ActiveLoans { get; set; }
    public string? ReturnUrl { get; set; }
    public bool CanArchive => ActiveLoans == 0;
}
