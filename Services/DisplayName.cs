using System.Text.RegularExpressions;

namespace AutoBooks.Services;

// Turns stored values such as "book_added", "bookAdded" or "users" into
// text for the screen. The database values never change.
public static class DisplayName
{
    public static string ToDisplayName(this string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        // Split camelCase: "bookAdded" -> "book Added".
        var spaced = Regex.Replace(value.Trim(), "([a-z0-9])([A-Z])", "$1 $2");
        spaced = spaced.Replace('_', ' ').Replace('-', ' ');

        var words = spaced.Split(' ', StringSplitOptions.RemoveEmptyEntries);

        return string.Join(' ', words.Select(word =>
            char.ToUpperInvariant(word[0]) + word[1..].ToLowerInvariant()));
    }

    // Same as above, but singular for entity names: "users" -> "User".
    public static string ToEntityDisplayName(this string? value)
    {
        var name = value.ToDisplayName();

        // "Settings" is already the name we want to show.
        if (name.Equals("Settings", StringComparison.OrdinalIgnoreCase))
        {
            return "Settings";
        }

        if (name.EndsWith("ies", StringComparison.OrdinalIgnoreCase) && name.Length > 3)
        {
            return name[..^3] + "y";
        }

        if (name.EndsWith("s", StringComparison.OrdinalIgnoreCase) &&
            !name.EndsWith("ss", StringComparison.OrdinalIgnoreCase) &&
            name.Length > 1)
        {
            return name[..^1];
        }

        return name;
    }
}
