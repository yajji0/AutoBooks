using MongoDB.Bson;

namespace AutoBooks.ViewModels.Borrowers;

public class BorrowerListViewModel
{
    public string Search { get; set; } = string.Empty;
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
    public string FullName { get; set; } = string.Empty;
    public string StudentId { get; set; } = string.Empty;
    public string Course { get; set; } = string.Empty;
    public string Contact { get; set; } = string.Empty;
    public string Status { get; set; } = "Active";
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
