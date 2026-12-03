using AutoBooks.ViewModels.MyBooks;
using MongoDB.Bson;

namespace AutoBooks.ViewModels.Admin;

public class PatronDetailViewModel
{
    public ObjectId Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string PhoneNumber { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string HomeBranchName { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime LastLoginAt { get; set; }

    public int ActiveLoans { get; set; }
    public int OverdueLoans { get; set; }
    public int CompletedLoans { get; set; }

    public List<LoanDetailViewModel> Loans { get; set; } = new();
    public List<ReservationDetailViewModel> Reservations { get; set; } = new();

    public bool IsActive => string.Equals(Status, "active", StringComparison.OrdinalIgnoreCase);
}
