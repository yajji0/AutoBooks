using MongoDB.Bson;

namespace AutoBooks.ViewModels.Account;

public class ProfileViewModel
{
    public ObjectId Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string PhoneNumber { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime? LastLoginAt { get; set; }

    public string Street { get; set; } = string.Empty;
    public string District { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public string Region { get; set; } = string.Empty;
    public string PostalCode { get; set; } = string.Empty;

    public ObjectId HomeBranchId { get; set; }
    public string HomeBranchName { get; set; } = string.Empty;
    public List<BranchOptionViewModel> Branches { get; set; } = new();

    public int ActiveLoans { get; set; }
    public int OverdueLoans { get; set; }
    public int CompletedLoans { get; set; }

    public string FullAddress => string.Join(", ", new[] { Street, District, City, Region, PostalCode }
        .Where(part => !string.IsNullOrWhiteSpace(part)));

    public bool IsActive => Status == "active";
    public string Initials => string.IsNullOrWhiteSpace(FullName)
        ? "?"
        : string.Concat(FullName.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Take(2)
            .Select(part => char.ToUpper(part[0])));
}
