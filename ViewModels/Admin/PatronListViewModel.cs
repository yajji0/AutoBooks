using MongoDB.Bson;

namespace AutoBooks.ViewModels.Admin;

public class PatronListViewModel
{
    public string Search { get; set; } = string.Empty;
    public string StatusFilter { get; set; } = string.Empty;
    public List<PatronRowViewModel> Patrons { get; set; } = new();
}

public class PatronRowViewModel
{
    public ObjectId Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string PhoneNumber { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string HomeBranchName { get; set; } = string.Empty;
    public int ActiveLoans { get; set; }
    public int OverdueLoans { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime LastLoginAt { get; set; }

    public bool IsActive => string.Equals(Status, "active", StringComparison.OrdinalIgnoreCase);
}
