namespace AutoBooks.ViewModels.Admin;

public class SettingsViewModel
{
    public int LoanPeriodDays { get; set; }
    public int MaxRenewals { get; set; }
    public int ReservationHoldHours { get; set; }
    public int OverdueGraceDays { get; set; }
    public int MaxActiveLoans { get; set; }
    public int InactivityDeactivationDays { get; set; }
    public decimal FinePerDayPhp { get; set; }
    public string Currency { get; set; } = "PHP";
}
