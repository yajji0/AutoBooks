using MongoDB.Bson;

namespace AutoBooks.ViewModels.Admin;

public class DeliveryDetailViewModel
{
    public ObjectId Id { get; set; }
    public string Reference { get; set; } = string.Empty;
    public string Source { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string ReceivedByName { get; set; } = string.Empty;
    public string BranchName { get; set; } = string.Empty;
    public string? Notes { get; set; }
    public DateTime ReceivedAt { get; set; }

    public List<DeliveryItemRowViewModel> Items { get; set; } = new();

    public int TotalCopies => Items.Sum(item => item.Quantity);
}

public class DeliveryItemRowViewModel
{
    public ObjectId BookId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Isbn13 { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public string ShelfLocation { get; set; } = string.Empty;
}
