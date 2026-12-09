namespace AutoBooks.Services;

public static class AuditActions
{
    public const string Login = "login";
    public const string Add = "add";
    public const string Update = "update";
    public const string Delete = "delete";
    public const string Checkout = "checkout";
    public const string Return = "return";
    public const string UpdateStatus = "update-status";
    public const string UpdateRole = "update-role";
    public const string CreateStaff = "create-staff";
    public const string ChangePassword = "change-password";
    public const string PasswordReset = "password-reset";
}

public static class AuditEntities
{
    public const string User = "user";
    public const string Book = "book";
    public const string Inventory = "inventory";
    public const string Loan = "loan";
    public const string Borrower = "borrower";
    public const string Settings = "settings";
}
