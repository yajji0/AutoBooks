namespace AutoBooks.Services;

// One spelling for borrower status. Older rows may have other casing.
public static class BorrowerStatus
{
    public const string Active = "active";
    public const string Blocked = "blocked";

    public static string Normalize(string? status) =>
        string.Equals(status, Blocked, StringComparison.OrdinalIgnoreCase) ? Blocked : Active;
}
