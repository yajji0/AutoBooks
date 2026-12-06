using AutoBooks.Data;
using AutoBooks.Models;
using AutoBooks.ViewModels.HowItWorks;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Driver;

namespace AutoBooks.Controllers
{
    public class HowItWorksController : Controller
    {
        private readonly MongoDBContext _db;

        public HowItWorksController(MongoDBContext db)
        {
            _db = db;
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var branches = await _db.Branches.Find(_ => true).SortBy(b => b.Name).ToListAsync();

            var model = new HowItWorksViewModel
            {
                TotalBooks = (int)await _db.Books.CountDocumentsAsync(_ => true),
                TotalBranches = branches.Count,
                Branches = branches.Select(branch => new BranchInfoViewModel
                {
                    Name = branch.Name,
                    Address = FormatAddress(branch.Address),
                    Phone = branch.Contact.Phone,
                    Email = branch.Contact.Email,
                    TodayHours = TodayHours(branch.OperatingHours),
                    IsOpenNow = IsOpenNow(branch.OperatingHours)
                }).ToList()
            };

            return View(model);
        }

        private static string FormatAddress(BranchAddress address)
        {
            return string.Join(", ", new[] { address.Street, address.District, address.City }
                .Where(part => !string.IsNullOrWhiteSpace(part)));
        }

        private static OperatingHours? TodayEntry(List<OperatingHours> hours)
        {
            var today = DateTime.Now.DayOfWeek.ToString();

            return hours.FirstOrDefault(h => string.Equals(h.Day, today, StringComparison.OrdinalIgnoreCase));
        }

        private static string TodayHours(List<OperatingHours> hours)
        {
            var entry = TodayEntry(hours);

            if (entry is null)
            {
                return "Hours not listed";
            }

            if (entry.Closed || string.IsNullOrEmpty(entry.Open) || string.IsNullOrEmpty(entry.Close))
            {
                return "Closed today";
            }

            return $"{entry.Open} - {entry.Close}";
        }

        private static bool IsOpenNow(List<OperatingHours> hours)
        {
            var entry = TodayEntry(hours);

            if (entry is null || entry.Closed ||
                !TimeSpan.TryParse(entry.Open, out var opens) ||
                !TimeSpan.TryParse(entry.Close, out var closes))
            {
                return false;
            }

            var now = DateTime.Now.TimeOfDay;

            return opens <= closes
                ? now >= opens && now < closes
                : now >= opens || now < closes;
        }
    }
}
