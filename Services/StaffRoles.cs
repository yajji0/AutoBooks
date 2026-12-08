namespace AutoBooks.Services;

// The exact values stored in the users collection. Keep the casing.
public static class StaffRoles
{
    public const string Admin = "admin";
    public const string Librarian = "librarian";

    // For [Authorize(Roles = ...)] on pages both staff roles may use.
    public const string Staff = Librarian + "," + Admin;

    public static readonly string[] All = { Librarian, Admin };
}
