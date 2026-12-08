using MongoDB.Bson;

namespace AutoBooks.ViewModels.Circulation;

public class CirculationIndexViewModel
{
    public string Search { get; set; } = string.Empty;
    public List<LoanRowViewModel> Loans { get; set; } = new();
}

public class LoanRowViewModel
{
    public ObjectId LoanId { get; set; }
    public string BorrowerName { get; set; } = string.Empty;
    public string StudentId { get; set; } = string.Empty;
    public string BookTitle { get; set; } = string.Empty;
    public string Isbn13 { get; set; } = string.Empty;
    public DateTime CheckedOutAt { get; set; }
    public DateTime DueAt { get; set; }
    public DateTime? ReturnedAt { get; set; }
    public string Status { get; set; } = string.Empty;
    public decimal? FineAmount { get; set; }
    public int DaysOverdue { get; set; }
}

public class CheckoutViewModel
{
    public string StudentId { get; set; } = string.Empty;
    public string Isbn { get; set; } = string.Empty;

    public bool CreateBorrower { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Course { get; set; } = string.Empty;
    public string Contact { get; set; } = string.Empty;
}

public class ReturnViewModel
{
    public string Isbn { get; set; } = string.Empty;
    public List<LoanRowViewModel> Matches { get; set; } = new();
}
