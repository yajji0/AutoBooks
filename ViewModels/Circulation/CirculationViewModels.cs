using MongoDB.Bson;

namespace AutoBooks.ViewModels.Circulation;

public class CirculationIndexViewModel
{
    public string FormToken { get; set; } = string.Empty;
    public string PolicyLine { get; set; } = string.Empty;
    public string Search { get; set; } = string.Empty;

    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
    public int TotalCount { get; set; }

    public int TotalPages => PageSize <= 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);
    public bool HasPrevious => Page > 1;
    public bool HasNext => Page < TotalPages;
    public int FirstIndex => TotalCount == 0 ? 0 : (Page - 1) * PageSize + 1;
    public int LastIndex => Math.Min(Page * PageSize, TotalCount);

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
    public string FormToken { get; set; } = string.Empty;
}

public class CheckoutViewModel
{
    public string FormToken { get; set; } = string.Empty;
    public List<string> CourseOptions { get; set; } = new();
    public string StudentId { get; set; } = string.Empty;
    public string Isbn { get; set; } = string.Empty;
    public string SelectedBookId { get; set; } = string.Empty;
    public string BookTitle { get; set; } = string.Empty;

    public bool CreateBorrower { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Course { get; set; } = string.Empty;
    public string Contact { get; set; } = string.Empty;
    public string ExistingName { get; set; } = string.Empty;
    public string ExistingContact { get; set; } = string.Empty;
    public string ExistingCourse { get; set; } = string.Empty;
    public string DuplicateChoice { get; set; } = string.Empty;
}

public class ReturnViewModel
{
    public string FormToken { get; set; } = string.Empty;
    public string Query { get; set; } = string.Empty;
    public string Isbn { get; set; } = string.Empty;
    public List<LoanRowViewModel> Matches { get; set; } = new();
}
