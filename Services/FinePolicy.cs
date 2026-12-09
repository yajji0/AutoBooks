namespace AutoBooks.Services
{
    public static class FinePolicy
    {
        // Full days late. A return inside the grace period gives no fine.
        public static decimal Fine(DateTime dueAt, DateTime returnedAt, int graceDays, decimal finePerDay)
        {
            var daysLate = (int)Math.Floor((UtcDate.AsUtc(returnedAt) - UtcDate.AsUtc(dueAt)).TotalDays);
            var fineDays = Math.Max(0, daysLate - Math.Max(0, graceDays));

            return fineDays * finePerDay;
        }
    }
}
