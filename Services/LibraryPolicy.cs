using AutoBooks.Data;
using AutoBooks.Models;
using MongoDB.Driver;

namespace AutoBooks.Services
{
    public static class LibraryPolicy
    {
        public static async Task<LibrarySettings> GetAsync(MongoDBContext db)
        {
            var settings = await db.Settings.Find(s => s.Id == "library_policy").FirstOrDefaultAsync();

            return settings ?? new LibrarySettings
            {
                LoanPeriodDays = 14,
                MaxRenewals = 2,
                OverdueGraceDays = 2,
                MaxActiveLoans = 5,
                FinePerDayPhp = 10m,
                Currency = "PHP"
            };
        }
    }
}
