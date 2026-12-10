namespace AutoBooks.Services;

public static class AuditActions
{
    public const string Login = "login";
    public const string LoginFailed = "login-failed";
    public const string Add = "add";
    public const string Update = "update";
    public const string Archive = "archive";
    public const string Restore = "restore";
    public const string Block = "block";
    public const string Unblock = "unblock";
    public const string Checkout = "checkout";
    public const string Return = "return";
    public const string UpdateStatus = "update-status";
    public const string UpdateRole = "update-role";
    public const string CreateStaff = "create-staff";
    public const string ChangePassword = "change-password";
    public const string PasswordReset = "password-reset";
    public const string ReportResolved = "report-resolved";
    public const string ReportReopened = "report-reopened";
    public const string ReportArchived = "report-archived";
    public const string ReportRestored = "report-restored";
}

public static class AuditEntities
{
    public const string User = "user";
    public const string Book = "book";
    public const string Inventory = "inventory";
    public const string Loan = "loan";
    public const string Borrower = "borrower";
    public const string Settings = "settings";
    public const string ErrorReport = "error-report";
}
