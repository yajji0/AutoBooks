using AutoBooks.Data;
using AutoBooks.Models;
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
            var now = DateTime.UtcNow;

            var inventory = await Db.Inventories.Find(_ => true).ToListAsync();
            var activeLoans = await Db.Loans.Find(l => l.ReturnedAt == null).ToListAsync();
            var borrowers = await Db.Borrowers.Find(_ => true).ToListAsync();

            var bookIds = inventory.Select(i => i.BookId).Concat(activeLoans.Select(l => l.BookId)).Distinct().ToList();
            var books = await Db.Books.Find(Builders<Book>.Filter.In(b => b.Id, bookIds)).ToListAsync();
            var bookLookup = books.ToDictionary(b => b.Id);
            var borrowerLookup = borrowers.ToDictionary(b => b.Id);

            // Due dates are stored as UTC; compare them as UTC so the count is stable across time zones.
            var overdue = activeLoans
                .Where(l => AsUtc(l.DueAt) < now)
                .OrderBy(l => AsUtc(l.DueAt))
                .ToList();

            var model = new OverviewDashboardViewModel
            {
                BooksInInventory = inventory.Sum(i => i.TotalCopies),
                TitlesTracked = inventory.Count,
                ActiveLoans = activeLoans.Count,
                OutOfStockTitles = inventory.Count(i => i.AvailableCount == 0),
                OverdueBooks = overdue.Count,
                InventorySnapshot = inventory
                    .OrderBy(i => i.AvailableCount)
                    .Take(6)
                    .Select(i => new InventoryRowViewModel
                    {
                        InventoryId = i.Id,
                        BookId = i.BookId,
                        Title = bookLookup.GetValueOrDefault(i.BookId)?.Title ?? string.Empty,
                        Authors = bookLookup.GetValueOrDefault(i.BookId)?.Authors ?? new List<string>(),
                        Isbn13 = bookLookup.GetValueOrDefault(i.BookId)?.Isbn13 ?? string.Empty,
                        Genre = bookLookup.GetValueOrDefault(i.BookId)?.Genre ?? string.Empty,
                        ShelfLocation = i.ShelfLocation,
                        AvailableCount = i.AvailableCount,
                        OnLoanCount = i.OnLoanCount,
                        TotalCopies = i.TotalCopies,
                        MinimumStockLevel = i.MinimumStockLevel
                    })
                    .ToList(),
                Overdue = overdue.Take(8).Select(l => new OverdueRowViewModel
                {
                    BorrowerName = borrowerLookup.GetValueOrDefault(l.BorrowerId)?.FullName ?? "Unknown borrower",
                    BookTitle = bookLookup.GetValueOrDefault(l.BookId)?.Title ?? string.Empty,
                    DueAt = l.DueAt,
                    DaysOverdue = Math.Max(1, (int)Math.Floor((now - AsUtc(l.DueAt)).TotalDays))
                }).ToList(),
                Activity = activeLoans
                    .OrderByDescending(l => l.CheckedOutAt)
                    .Take(8)
                    .Select(l => new ActivityRowViewModel
                    {
                        Title = bookLookup.GetValueOrDefault(l.BookId)?.Title ?? string.Empty,
                        Description = $"Borrowed by {borrowerLookup.GetValueOrDefault(l.BorrowerId)?.FullName ?? "a borrower"}",
                        At = l.CheckedOutAt
                    })
                    .ToList()
            };

            return View(model);
        }

        private static DateTime AsUtc(DateTime value) =>
            value.Kind == DateTimeKind.Utc ? value : DateTime.SpecifyKind(value, DateTimeKind.Utc);
    }
}
