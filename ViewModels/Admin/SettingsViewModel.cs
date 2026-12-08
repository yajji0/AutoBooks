namespace AutoBooks.ViewModels.Admin;

public class SettingsViewModel
{
    public string LibraryName { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string ContactEmail { get; set; } = string.Empty;
    public string ContactPhone { get; set; } = string.Empty;

    public int LoanPeriodDays { get; set; }
    public int MaxRenewals { get; set; }
    public int OverdueGraceDays { get; set; }
    public int MaxActiveLoans { get; set; }
    public decimal FinePerDayPhp { get; set; }
    public string Currency { get; set; } = "PHP";
}
