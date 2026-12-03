using MongoDB.Bson;

namespace AutoBooks.ViewModels.MyBooks;

public class MyBooksDashboardViewModel
{
    public string FullName { get; set; } = string.Empty;
    public ObjectId HomeBranchId { get; set; }
    public string HomeBranchName { get; set; } = string.Empty;

    public List<LoanDetailViewModel> ActiveLoans { get; set; } = new();
    public List<ReservationDetailViewModel> Reservations { get; set; } = new();
    public List<ActivityItemViewModel> RecentActivity { get; set; } = new();

    public int CompletedLoanCount { get; set; }
    public int UnreadNotificationCount { get; set; }

    public int ActiveLoanCount => ActiveLoans.Count;
    public int OverdueCount => ActiveLoans.Count(l => l.IsOverdue);
    public int ReservationCount => Reservations.Count;
    public decimal OutstandingFines => ActiveLoans.Sum(l => l.FineAmount ?? 0);

    public bool HasActiveLoans => ActiveLoans.Count > 0;
    public bool HasReservations => Reservations.Count > 0;
    public bool HasActivity => RecentActivity.Count > 0;
    public bool HasUnreadNotifications => UnreadNotificationCount > 0;

    public LoanDetailViewModel? NextDueLoan => ActiveLoans
        .Where(l => !l.IsReturned)
        .OrderBy(l => l.DueAt)
        .FirstOrDefault();

    public List<LoanDetailViewModel> OverdueLoans => ActiveLoans.Where(l => l.IsOverdue).ToList();
}
