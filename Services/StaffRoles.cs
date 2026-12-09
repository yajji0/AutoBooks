namespace AutoBooks.Services;

public static class StaffRoles
{
    public const string Admin = "admin";
    public const string Librarian = "librarian";

    public const string Staff = Librarian + "," + Admin;

    public static readonly string[] All = { Librarian, Admin };
}
