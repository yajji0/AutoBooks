namespace AutoBooks.Services;

public static class IsbnValidator
{
    public const string InvalidMessage = "This ISBN is not valid. Check the digits on the back cover.";

    // Remove only spaces and dashes. Any other letter stays, so checking fails.
    public static string Clean(string? isbn) =>
        (isbn ?? string.Empty).Replace(" ", string.Empty).Replace("-", string.Empty).ToUpperInvariant();

    public static bool IsValid(string? isbn)
    {
        var s = Clean(isbn);
        if (s.Length == 10) return IsValid10(s);
        if (s.Length == 13) return s.All(char.IsDigit) && IsValid13(s);
        return false;
    }

    private static bool IsValid10(string s)
    {
        if (!s[..9].All(char.IsDigit)) return false;
        var sum = 0;
        for (var i = 0; i < 10; i++)
        {
            var v = s[i] == 'X' ? 10 : s[i] - '0';
            if (s[i] == 'X' && i != 9) return false;
            sum += v * (10 - i);
        }
        return sum % 11 == 0;
    }

    private static bool IsValid13(string s)
    {
        var sum = 0;
        for (var i = 0; i < 13; i++) sum += (s[i] - '0') * (i % 2 == 0 ? 1 : 3);
        return sum % 10 == 0;
    }
}
