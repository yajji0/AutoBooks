using MongoDB.Bson;
using System.ComponentModel.DataAnnotations;

namespace AutoBooks.ViewModels.Borrowers;

public class BorrowerListViewModel
{
    public string Search { get; set; } = string.Empty;

    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
    public int TotalCount { get; set; }

    public int TotalPages => PageSize <= 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);
    public bool HasPrevious => Page > 1;
    public bool HasNext => Page < TotalPages;
    public int FirstIndex => TotalCount == 0 ? 0 : (Page - 1) * PageSize + 1;
    public int LastIndex => Math.Min(Page * PageSize, TotalCount);

    public List<BorrowerRowViewModel> Borrowers { get; set; } = new();
}

public class BorrowerRowViewModel
{
    public ObjectId Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string StudentId { get; set; } = string.Empty;
    public string Course { get; set; } = string.Empty;
    public string Contact { get; set; } = string.Empty;
    public string Status { get; set; } = "Active";
    public int ActiveLoans { get; set; }
    public int OverdueLoans { get; set; }
}

public class BorrowerFormViewModel
{
    public string Id { get; set; } = string.Empty;

    [Required(ErrorMessage = "Enter the borrower's full name.")]
    [StringLength(100, MinimumLength = 2, ErrorMessage = "Name must be 2 to 100 characters.")]
    public string FullName { get; set; } = string.Empty;
    [Required(ErrorMessage = "Enter a student ID.")]
    [StringLength(20, MinimumLength = 3, ErrorMessage = "Student ID must be 3 to 20 characters.")]
    [RegularExpression(@"^[A-Za-z0-9\-]+$", ErrorMessage = "Student ID may use only letters, numbers, and dashes.")]
    public string StudentId { get; set; } = string.Empty;
    [StringLength(100, ErrorMessage = "Course must be at most 100 characters.")]
    public string Course { get; set; } = string.Empty;
    [StringLength(254, ErrorMessage = "Contact is too long.")]
    public string Contact { get; set; } = string.Empty;
    public string Status { get; set; } = "Active";
    public string ExistingName { get; set; } = string.Empty;
    public string ExistingContact { get; set; } = string.Empty;
    public string ExistingCourse { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
}

public class BorrowerDetailsViewModel
{
    public ObjectId Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string StudentId { get; set; } = string.Empty;
    public string Course { get; set; } = string.Empty;
    public string Contact { get; set; } = string.Empty;
    public string Status { get; set; } = "Active";
    public int ActiveLoans { get; set; }
    public int OverdueLoans { get; set; }
    public List<BorrowerLoanRowViewModel> Loans { get; set; } = new();
}

public class BorrowerLoanRowViewModel
{
    public ObjectId LoanId { get; set; }
    public string BookTitle { get; set; } = string.Empty;
    public DateTime CheckedOutAt { get; set; }
    public DateTime DueAt { get; set; }
    public DateTime? ReturnedAt { get; set; }
    public string Status { get; set; } = string.Empty;
    public decimal? FineAmount { get; set; }
    public int DaysOverdue { get; set; }
}
