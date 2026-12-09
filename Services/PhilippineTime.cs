namespace AutoBooks.Services
{
    // The library runs on Philippine Standard Time (UTC+8).
    // The database keeps UTC. Every screen shows this zone.
    public static class PhilippineTime
    {
        public static readonly TimeZoneInfo Zone = LoadZone();

        public static DateTime Now => TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, Zone);

        public static DateTime FromUtc(DateTime value) =>
            TimeZoneInfo.ConvertTimeFromUtc(UtcDate.AsUtc(value), Zone);

        private static TimeZoneInfo LoadZone()
        {
            // Windows and Linux use different names for the same zone.
            foreach (var id in new[] { "Asia/Manila", "Singapore Standard Time" })
            {
                try
                {
                    return TimeZoneInfo.FindSystemTimeZoneById(id);
                }
                catch (TimeZoneNotFoundException)
                {
                }
                catch (InvalidTimeZoneException)
                {
                }
            }

            // The Philippines has no daylight saving time, so a fixed +8 is exact.
            return TimeZoneInfo.CreateCustomTimeZone(
                "PHT", TimeSpan.FromHours(8), "Philippine Standard Time", "Philippine Standard Time");
        }
    }
}
