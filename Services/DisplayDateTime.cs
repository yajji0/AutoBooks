namespace AutoBooks.Services
{
    // Display helper: storage stays UTC in MongoDB. The app shows Philippine
    // time with a fixed UTC+8 offset (the Philippines has no daylight saving),
    // so it does not depend on time zone data in the container.
    public static class PhilippineTime
    {
        private static readonly TimeSpan PhtOffset = TimeSpan.FromHours(8);

        public static DateTimeOffset ToPht(DateTime utc)
            => new DateTimeOffset(DateTime.SpecifyKind(utc, DateTimeKind.Utc)).ToOffset(PhtOffset);

        // Compatibility used by older views: current PHT time, fixed +8 offset.
        public static DateTimeOffset Now => ToPht(DateTime.UtcNow);

        public static DateTimeOffset FromUtc(DateTime utc) => ToPht(utc);

        // Lists: "Dec 9, 2:33 PM"
        public static string List(DateTime? utc)
        {
            if (utc == null) return "";
            return ToPht(utc.Value).ToString("MMM d, h:mm tt");
        }

        public static string List(DateTime utc) => List((DateTime?)utc);

        // Details: "Dec 9, 2026, 2:33 PM"
        public static string Detail(DateTime? utc)
        {
            if (utc == null) return "";
            return ToPht(utc.Value).ToString("MMM d, yyyy, h:mm tt");
        }

        public static string Detail(DateTime utc) => Detail((DateTime?)utc);

        // Due dates (date only): "Dec 24, 2026"
        public static string Date(DateTime? utc)
        {
            if (utc == null) return "";
            return ToPht(utc.Value).ToString("MMM d, yyyy");
        }

        public static string Date(DateTime utc) => Date((DateTime?)utc);

        // ISO value for <time datetime="..."> (UTC instant).
        public static string Iso(DateTime utc)
            => new DateTimeOffset(DateTime.SpecifyKind(utc, DateTimeKind.Utc)).ToString("O");
    }

    public static class DisplayDateTime
    {
        public static string List(DateTime? utc) => PhilippineTime.List(utc);
        public static string Detail(DateTime? utc) => PhilippineTime.Detail(utc);
        public static string Date(DateTime? utc) => PhilippineTime.Date(utc);
    }
}
