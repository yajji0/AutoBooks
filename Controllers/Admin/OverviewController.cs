using AutoBooks.Data;
using AutoBooks.Models;
using AutoBooks.Services;
using AutoBooks.ViewModels.Admin;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Bson;
using MongoDB.Driver;

namespace AutoBooks.Controllers.Admin
{
    public class OverviewController : AdminControllerBase
    {
        public OverviewController(MongoDBContext db) : base(db)
        {
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var branch = await CurrentBranchAsync();
            var branchId = branch?.Id ?? ObjectId.Empty;
            var now = DateTime.UtcNow;

            var inventory = await Db.Inventories.Find(i => i.BranchId == branchId).ToListAsync();
            var activeLoans = await Db.Loans.Find(l => l.BranchId == branchId && l.ReturnedAt == null).ToListAsync();
            var readyReservations = (int)await Db.Reservations
                .CountDocumentsAsync(r => r.BranchId == branchId && r.Status == "ready");

            var bookIds = inventory.Select(i => i.BookId).Concat(activeLoans.Select(l => l.BookId)).Distinct().ToList();
            var books = await Db.Books.Find(Builders<Book>.Filter.In(b => b.Id, bookIds)).ToListAsync();
            var bookLookup = books.ToDictionary(b => b.Id);

            var overdue = activeLoans.Where(l => l.DueAt < now).OrderBy(l => l.DueAt).ToList();
            var patronIds = activeLoans.Select(l => l.UserId).Distinct().ToList();
            var patrons = await Db.Users.Find(Builders<ApplicationUser>.Filter.In(u => u.Id, patronIds)).ToListAsync();
            var patronLookup = patrons.ToDictionary(p => p.Id);

            var model = new OverviewDashboardViewModel
            {
                BranchName = branch?.Name ?? string.Empty,
                BooksInInventory = inventory.Sum(i => i.TotalCopies),
                ActiveLoans = activeLoans.Count,
                ReservedForPickup = readyReservations,
                OverdueBooks = overdue.Count,
                InventorySnapshot = inventory
                    .Where(i => i.TotalCopies > 0)
                    .OrderBy(i => i.AvailableCount)
                    .Take(6)
                    .Select(i => new InventoryRowViewModel
                    {
                        BookId = i.BookId,
                        Title = bookLookup.GetValueOrDefault(i.BookId)?.Title ?? string.Empty,
                        Authors = bookLookup.GetValueOrDefault(i.BookId)?.Authors ?? new List<string>(),
                        Isbn13 = bookLookup.GetValueOrDefault(i.BookId)?.Isbn13 ?? string.Empty,
                        Genre = bookLookup.GetValueOrDefault(i.BookId)?.Genre ?? string.Empty,
                        ShelfLocation = i.ShelfLocation,
                        AvailableCount = i.AvailableCount,
                        ReservedCount = i.ReservedCount,
                        TotalCopies = i.TotalCopies
                    })
                    .ToList(),
                Overdue = overdue.Take(8).Select(l => new OverdueRowViewModel
                {
                    PatronName = patronLookup.GetValueOrDefault(l.UserId)?.FullName ?? string.Empty,
                    BookTitle = bookLookup.GetValueOrDefault(l.BookId)?.Title ?? string.Empty,
                    DueAt = l.DueAt,
                    DaysOverdue = Math.Max(1, (int)Math.Floor((now - l.DueAt).TotalDays))
                }).ToList(),
                Activity = activeLoans
                    .OrderByDescending(l => l.CheckedOutAt)
                    .Take(8)
                    .Select(l => new ActivityRowViewModel
                    {
                        Title = bookLookup.GetValueOrDefault(l.BookId)?.Title ?? string.Empty,
                        Description = $"Borrowed by {patronLookup.GetValueOrDefault(l.UserId)?.FullName ?? "a patron"}",
                        At = l.CheckedOutAt
                    })
                    .ToList()
            };

            return View(model);
        }

        [HttpGet]
        public async Task<IActionResult> SyncCoordinates([FromServices] LocationService locations)
        {
            var updated = await locations.SyncBranchCoordinatesAsync();

            return Content($"{updated} branches updated.");
        }
    }
}
