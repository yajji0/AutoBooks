using System.Text.RegularExpressions;

namespace AutoBooks.Services
{
    // Student ID rule (Step 6): exactly 11 digits, numbers only.
    // Spaces and dashes are stripped while typing / on save.
    public static class StudentId
    {
        public const string ErrorMessage = "Student ID must be 11 digits, numbers only. Example: 02000381273";
        public const string Hint = "Student ID is 11 digits, numbers only. Example: 02000381273";
        public const string Placeholder = "e.g. 02000381273";

        public static string Clean(string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) return string.Empty;
            var chars = value.Where(c => c != ' ' && c != '-' && c != '\t').ToArray();
            return new string(chars).Trim();
        }

        public static bool IsValid(string? value)
        {
            var v = Clean(value);
            return v.Length == 11 && v.All(char.IsDigit);
        }
    }

    // Contact rule: mobile numbers only, in +63 or 09 form.
    public static class ContactNumber
    {
        public const string ErrorMessage = "Contact must be a mobile number. Example: 09193249424 or +639193249424";
        public const string Hint = "Mobile number only. Example: 09193249424 or +639193249424";
        public const string Placeholder = "e.g. 09193249424";

        public static string Clean(string? value) => (value ?? string.Empty).Trim().Replace(" ", string.Empty).Replace("-", string.Empty);

        // Empty is allowed. Otherwise: 09 + 9 digits, or +639 + 9 digits.
        public static bool IsValid(string? value)
        {
            var v = Clean(value);
            if (v.Length == 0) return true;
            return Regex.IsMatch(v, @"^(09|\+639)[0-9]{9}$");
        }
    }

    public static class BlockReasons
    {
        public static readonly string[] Options =
        {
            "Left the school or organization", "Misuse of the system", "Overdue items",
            "Requested by administration", "Other"
        };
        public const string Other = "Other";
        public const string OverdueAuto = "Overdue loans";
    }

    public static class ArchiveView
    {
        public const string Active = "active";
        public const string Archived = "archived";
        public const string All = "all";

        public static string Normalize(string? value) => (value ?? "").Trim().ToLowerInvariant() switch
        {
            Archived => Archived,
            All => All,
            _ => Active
        };
    }
}
