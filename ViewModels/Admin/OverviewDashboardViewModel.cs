namespace AutoBooks.ViewModels.Admin;

public class OverviewDashboardViewModel
{
    public int BooksInInventory { get; set; }
    public int TitlesTracked { get; set; }
    public int ActiveLoans { get; set; }
    public int OutOfStockTitles { get; set; }
    public int OverdueBooks { get; set; }

    public List<InventoryRowViewModel> InventorySnapshot { get; set; } = new();
    public List<OverdueRowViewModel> Overdue { get; set; } = new();
    public List<ActivityRowViewModel> Activity { get; set; } = new();
}

public class OverdueRowViewModel
{
    public string BorrowerName { get; set; } = string.Empty;
    public string BookTitle { get; set; } = string.Empty;
    public DateTime DueAt { get; set; }
    public int DaysOverdue { get; set; }
}

public class ActivityRowViewModel
{
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public DateTime At { get; set; }
}
