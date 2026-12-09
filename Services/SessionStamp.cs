namespace AutoBooks.Services
{
    // A password reset writes a new stamp on the staff row. A cookie that carries
    // the old stamp must stop working.
    public static class SessionStamp
    {
        public static bool Matches(string? saved, string? claimed) =>
            string.Equals(saved ?? string.Empty, claimed ?? string.Empty, StringComparison.Ordinal);
    }
}
