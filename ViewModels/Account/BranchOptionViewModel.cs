using MongoDB.Bson;

namespace AutoBooks.ViewModels.Account;

public class BranchOptionViewModel
{
    public ObjectId Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public string DisplayName => string.IsNullOrEmpty(City) ? Name : $"{Name} ({City})";
}
