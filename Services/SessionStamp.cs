namespace AutoBooks.Services
{
    public static class SessionStamp
    {
        public static bool Matches(string? saved, string? claimed) =>
            string.Equals(saved ?? string.Empty, claimed ?? string.Empty, StringComparison.Ordinal);
    }
}
