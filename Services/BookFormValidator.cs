using System.Text.RegularExpressions;

namespace AutoBooks.Services;

public static class BookFormValidator
{
    public static string Collapse(string? value) =>
        string.Join(' ', (value ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    public static bool HasLetterOrDigit(string? s) => !string.IsNullOrEmpty(s) && s.Any(char.IsLetterOrDigit);
    public static bool HasLetter(string? s) => !string.IsNullOrEmpty(s) && s.Any(char.IsLetter);

    public static bool ValidShelf(string? s) =>
        string.IsNullOrEmpty(s) || (s.Length <= 20 && Regex.IsMatch(s, @"^[A-Za-z0-9.\- ]+$"));

    public static bool ValidCoverUrl(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return true;
        if (s.Length > 500) return false;
        return Uri.TryCreate(s.Trim(), UriKind.Absolute, out var u)
            && (u.Scheme == Uri.UriSchemeHttp || u.Scheme == Uri.UriSchemeHttps);
    }


    // Free text fields (Genre, Category, Language, Description): trim only, then
    // silently cut at a generous limit. Any text is accepted. Never an error.
    public static string FreeText(string? value, int maxLength)
    {
        var v = (value ?? string.Empty).Trim();
        return v.Length <= maxLength ? v : v[..maxLength];
    }

    public static readonly string[] GenreStarters =
        { "Fiction", "Non-Fiction", "Science", "Technology", "History", "Biography", "Reference", "Children's", "Education" };
    public static readonly string[] LanguageStarters =
        { "English", "Filipino", "Tagalog", "Cebuano", "Ilocano", "Spanish", "Japanese", "Korean", "Chinese", "French" };

    // Distinct, sorted, case-insensitive suggestions: starter list + values already in the books.
    public static List<string> Suggestions(string[] starters, IEnumerable<string?> existing)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var list = new List<string>();
        foreach (var v in starters.Concat(existing))
        {
            // A stored value may be a comma list; suggest each part on its own.
            foreach (var part in (v ?? string.Empty).Split(','))
            {
                var c = Collapse(part);
                if (c.Length > 0 && seen.Add(c)) list.Add(c);
            }
        }
        return list.OrderBy(v => v, StringComparer.OrdinalIgnoreCase).ToList();
    }

    // Returns error or null. All rules from item 3.
    public static string? Check(string isbn, string title, string authors, string publisher, int? year, int? pages, string shelf, string cover, int copies, int minStock)
    {
        if (!IsbnValidator.IsValid(isbn)) return IsbnValidator.InvalidMessage;
        var t = Collapse(title);
        if (t.Length < 2 || t.Length > 200 || !HasLetterOrDigit(t)) return "Title must be 2 to 200 characters with a letter or digit.";
        var auth = (authors ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(Collapse).ToList();
        if (auth.Count == 0 || auth.Count > 10 || auth.Any(a => a.Length < 2 || a.Length > 100 || !a.Any(char.IsLetter)))
            return "Authors: each 2 to 100 characters with a letter, at most 10 authors.";
        var pub = Collapse(publisher);
        if (pub.Length > 100 || (pub.Length > 0 && !HasLetter(pub))) return "Publisher must be at most 100 characters and contain a letter.";
        var nextYear = DateTime.UtcNow.Year + 1;
        if (year.HasValue && (year < 1450 || year > nextYear)) return $"Published year must be 1450 to {nextYear}.";
        if (pages.HasValue && (pages < 1 || pages > 10000)) return "Pages must be 1 to 10000.";
        if (copies < 1 || copies > 999) return "Copies must be 1 to 999.";
        if (minStock < 0 || minStock > 100) return "Minimum stock level must be 0 to 100.";
        if (!ValidShelf(Collapse(shelf))) return "Shelf location may use only letters, numbers, dashes, dots, and spaces (max 20).";
        if (!ValidCoverUrl(cover)) return "Cover image URL must be a valid http or https link.";
        return null;
    }
}
