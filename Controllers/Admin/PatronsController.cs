using AutoBooks.Data;
using AutoBooks.Models;
using AutoBooks.ViewModels.Admin;
using AutoBooks.ViewModels.MyBooks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Bson;
using MongoDB.Driver;
using System.Text.RegularExpressions;

namespace AutoBooks.Controllers.Admin
{
    public class PatronsController : AdminControllerBase
    {
        public PatronsController(MongoDBContext db) : base(db)
        {
        }

        [HttpGet]
        public async Task<IActionResult> Index(string? search, string? status)
        {
            var model = new PatronListViewModel
            {
                Search = search?.Trim() ?? string.Empty,
                StatusFilter = status ?? string.Empty
            };

            var patrons = await Db.Users
                .Find(u => u.Role == "patron")
                .SortBy(u => u.FullName)
                .ToListAsync();

            var branches = await Db.Branches.Find(_ => true).ToListAsync();
            var branchLookup = branches.ToDictionary(b => b.Id);

            if (!string.IsNullOrEmpty(model.Search))
            {
                var pattern = new Regex(Regex.Escape(model.Search), RegexOptions.IgnoreCase);

                patrons = patrons
                    .Where(u => pattern.IsMatch(u.FullName) || pattern.IsMatch(u.Email) || pattern.IsMatch(u.PhoneNumber))
                    .ToList();
            }

            if (!string.IsNullOrEmpty(model.StatusFilter))
            {
                patrons = patrons
                    .Where(u => string.Equals(u.Status, model.StatusFilter, StringComparison.OrdinalIgnoreCase))
                    .ToList();
            }

            model.Patrons = patrons.Select(u => new PatronRowViewModel
            {
                Id = u.Id,
                FullName = u.FullName,
                Email = u.Email,
                PhoneNumber = u.PhoneNumber,
                Status = u.Status,
                HomeBranchName = branchLookup.GetValueOrDefault(u.HomeBranchId)?.Name ?? string.Empty,
                ActiveLoans = u.Stats.ActiveLoans,
                OverdueLoans = u.Stats.OverdueLoans,
                CreatedAt = u.CreatedAt,
                LastLoginAt = u.LastLoginAt
            }).ToList();

            return View(model);
        }

        [HttpGet]
        public async Task<IActionResult> Details(string id)
        {
            if (!ObjectId.TryParse(id, out var patronId))
            {
                return NotFound();
            }

            var patron = await Db.Users.Find(u => u.Id == patronId).FirstOrDefaultAsync();

            if (patron is null)
            {
                return NotFound();
            }

            var loans = await Db.Loans.Find(l => l.UserId == patronId).SortByDescending(l => l.CheckedOutAt).ToListAsync();
            var reservations = await Db.Reservations.Find(r => r.UserId == patronId).SortByDescending(r => r.ReservedAt).ToListAsync();

            var bookIds = loans.Select(l => l.BookId).Concat(reservations.Select(r => r.BookId)).Distinct().ToList();
            var branchIds = loans.Select(l => l.BranchId).Concat(reservations.Select(r => r.BranchId)).Distinct().ToList();

            var books = await Db.Books.Find(Builders<Book>.Filter.In(b => b.Id, bookIds)).ToListAsync();
            var branches = await Db.Branches.Find(Builders<Branch>.Filter.In(b => b.Id, branchIds)).ToListAsync();
            var inventories = await Db.Inventories.Find(Builders<Inventory>.Filter.In(i => i.BookId, bookIds)).ToListAsync();

            var bookLookup = books.ToDictionary(b => b.Id);
            var branchLookup = branches.ToDictionary(b => b.Id);
            var policy = await Db.Settings.Find(s => s.Id == "library_policy").FirstOrDefaultAsync()
                ?? new LibrarySettings { MaxRenewals = 2 };

            var model = new PatronDetailViewModel
            {
                Id = patron.Id,
                FullName = patron.FullName,
                Email = patron.Email,
                PhoneNumber = patron.PhoneNumber,
                Role = patron.Role,
                Status = patron.Status,
                HomeBranchName = branchLookup.GetValueOrDefault(patron.HomeBranchId)?.Name ?? string.Empty,
                CreatedAt = patron.CreatedAt,
                LastLoginAt = patron.LastLoginAt,
                ActiveLoans = loans.Count(l => l.ReturnedAt is null),
                OverdueLoans = loans.Count(l => l.ReturnedAt is null && l.DueAt < DateTime.UtcNow),
                CompletedLoans = loans.Count(l => l.ReturnedAt is not null),
                Loans = loans.Select(l =>
                {
                    var book = bookLookup.GetValueOrDefault(l.BookId);
                    var branch = branchLookup.GetValueOrDefault(l.BranchId);

                    return new LoanDetailViewModel
                    {
                        Id = l.Id,
                        BookId = l.BookId,
                        BranchId = l.BranchId,
                        Title = book?.Title ?? string.Empty,
                        Subtitle = book?.Subtitle ?? string.Empty,
                        Authors = book?.Authors ?? new List<string>(),
                        CoverUrl = book?.CoverUrl ?? string.Empty,
                        Isbn13 = book?.Isbn13 ?? string.Empty,
                        BranchName = branch?.Name ?? string.Empty,
                        BranchAddress = branch is null ? string.Empty : FormatAddress(branch.Address),
                        BranchPhone = branch?.Contact.Phone ?? string.Empty,
                        CheckedOutAt = l.CheckedOutAt,
                        DueAt = l.DueAt,
                        ReturnedAt = l.ReturnedAt,
                        Status = l.Status,
                        RenewalCount = l.RenewalCount,
                        MaxRenewals = policy.MaxRenewals,
                        FineAmount = l.FineAmount
                    };
                }).ToList(),
                Reservations = reservations.Select(r =>
                {
                    var book = bookLookup.GetValueOrDefault(r.BookId);
                    var branch = branchLookup.GetValueOrDefault(r.BranchId);
                    var inventory = inventories.FirstOrDefault(i => i.BookId == r.BookId && i.BranchId == r.BranchId);

                    return new ReservationDetailViewModel
                    {
                        Id = r.Id,
                        BookId = r.BookId,
                        BranchId = r.BranchId,
                        Title = book?.Title ?? string.Empty,
                        Subtitle = book?.Subtitle ?? string.Empty,
                        Authors = book?.Authors ?? new List<string>(),
                        CoverUrl = book?.CoverUrl ?? string.Empty,
                        Isbn13 = book?.Isbn13 ?? string.Empty,
                        BranchName = branch?.Name ?? string.Empty,
                        BranchAddress = branch is null ? string.Empty : FormatAddress(branch.Address),
                        BranchPhone = branch?.Contact.Phone ?? string.Empty,
                        ShelfLocation = inventory?.ShelfLocation ?? string.Empty,
                        Status = r.Status,
                        ReservedAt = r.ReservedAt,
                        ExpiresAt = r.ExpiresAt,
                        PickedUpAt = r.PickedUpAt,
                        CancelledAt = r.CancelledAt,
                        CancelReason = r.CancelReason,
                        TotalCopies = inventory?.TotalCopies ?? 0,
                        AvailableCount = inventory?.AvailableCount ?? 0
                    };
                }).ToList()
            };

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "admin")]
        public async Task<IActionResult> Deactivate(string id)
        {
            if (!ObjectId.TryParse(id, out var patronId))
            {
                return NotFound();
            }

            var patron = await Db.Users.Find(u => u.Id == patronId && u.Role == "patron").FirstOrDefaultAsync();

            if (patron is null)
            {
                return NotFound();
            }

            await Db.Users.UpdateOneAsync(u => u.Id == patron.Id, Builders<ApplicationUser>.Update
                .Set(u => u.Status, "deactivated")
                .Set(u => u.DeactivatedAt, DateTime.UtcNow)
                .Set(u => u.UpdatedAt, DateTime.UtcNow));

            TempData["PatronMessage"] = $"{patron.FullName} was deactivated.";

            return RedirectToAction(nameof(Details), new { id });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Reactivate(string id)
        {
            if (!ObjectId.TryParse(id, out var patronId))
            {
                return NotFound();
            }

            var patron = await Db.Users.Find(u => u.Id == patronId && u.Role == "patron").FirstOrDefaultAsync();

            if (patron is null)
            {
                return NotFound();
            }

            await Db.Users.UpdateOneAsync(u => u.Id == patron.Id, Builders<ApplicationUser>.Update
                .Set(u => u.Status, "active")
                .Set(u => u.ReactivatedAt, DateTime.UtcNow)
                .Set(u => u.UpdatedAt, DateTime.UtcNow));

            TempData["PatronMessage"] = $"{patron.FullName} was reactivated.";

            return RedirectToAction(nameof(Details), new { id });
        }
    }
}
