namespace AutoBooks.Services
{
    // Dates are saved as UTC. A value read back can be marked Unspecified, which
    // makes arithmetic wrong. Treat every saved value as UTC.
    public static class UtcDate
    {
        public static DateTime AsUtc(DateTime value) =>
            value.Kind == DateTimeKind.Utc ? value : DateTime.SpecifyKind(value, DateTimeKind.Utc);
    }
}
