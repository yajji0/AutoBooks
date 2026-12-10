using System.Text.RegularExpressions;

namespace AutoBooks.Services;

// Rules for a person's name: letters from any language, spaces, and . ' - ,
public static class PersonName
{
    public const string Message = "Name can only contain letters, spaces, and . ' - , (no numbers).";

    private static readonly Regex Allowed = new(@"^[\p{L}\p{M}][\p{L}\p{M} '\-.,]*$", RegexOptions.Compiled);

    public static string Clean(string? value) =>
        Regex.Replace((value ?? string.Empty).Trim(), @"\s+", " ");

    public static bool IsValid(string? value)
    {
        var name = Clean(value);

        if (name.Length < 2 || name.Length > 100 || !Allowed.IsMatch(name))
        {
            return false;
        }

        return name.Count(char.IsLetter) >= 2;
    }
}
