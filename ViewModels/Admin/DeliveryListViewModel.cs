using MongoDB.Bson;

namespace AutoBooks.ViewModels.Admin;

public class DeliveryListViewModel
{
    public string BranchName { get; set; } = string.Empty;
    public List<DeliveryRowViewModel> Deliveries { get; set; } = new();
}

public class DeliveryRowViewModel
{
    public ObjectId Id { get; set; }
    public string Reference { get; set; } = string.Empty;
    public string Source { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string ReceivedByName { get; set; } = string.Empty;
    public int TitleCount { get; set; }
    public int TotalCopies { get; set; }
    public string? Notes { get; set; }
    public DateTime ReceivedAt { get; set; }
}
