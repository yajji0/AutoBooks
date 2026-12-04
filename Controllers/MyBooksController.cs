using AutoBooks.Data;
using AutoBooks.Models;
using AutoBooks.ViewModels.MyBooks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Bson;
using MongoDB.Driver;
using System.Security.Claims;

namespace AutoBooks.Controllers
{
    [Authorize]
    public class MyBooksController : Controller
    {
        private readonly MongoDBContext _db;

        public MyBooksController(MongoDBContext db)
        {
            _db = db;
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var user = await CurrentUserAsync();

            if (user is null)
            {
                return Challenge();
            }

            var policy = await LoadPolicyAsync();

            var loans = await _db.Loans
                .Find(loan => loan.UserId == user.Id)
                .SortByDescending(loan => loan.CheckedOutAt)
                .ToListAsync();

            var reservations = await _db.Reservations
                .Find(reservation => reservation.UserId == user.Id)
                .SortByDescending(reservation => reservation.ReservedAt)
                .ToListAsync();

            var bookIds = loans.Select(loan => loan.BookId)
                .Concat(reservations.Select(reservation => reservation.BookId))
                .Distinct()
                .ToList();

            var branchIds = loans.Select(loan => loan.BranchId)
                .Concat(reservations.Select(reservation => reservation.BranchId))
                .Append(user.HomeBranchId)
                .Distinct()
                .ToList();

            var books = await _db.Books.Find(Builders<Book>.Filter.In(b => b.Id, bookIds)).ToListAsync();
            var branches = await _db.Branches.Find(Builders<Branch>.Filter.In(b => b.Id, branchIds)).ToListAsync();
            var inventories = await _db.Inventories.Find(Builders<Inventory>.Filter.In(i => i.BookId, bookIds)).ToListAsync();

            var bookLookup = books.ToDictionary(book => book.Id);
            var branchLookup = branches.ToDictionary(branch => branch.Id);

            var activeLoans = loans
                .Where(loan => loan.ReturnedAt is null)
                .Select(loan => BuildLoan(loan, bookLookup, branchLookup, policy))
                .ToList();

            var openReservations = reservations
                .Where(reservation => reservation.PickedUpAt is null && reservation.CancelledAt is null)
                .ToList();

            var queue = openReservations.Count == 0
                ? new List<Reservation>()
                : await _db.Reservations.Find(Builders<Reservation>.Filter.In(r => r.BookId, openReservations.Select(r => r.BookId).Distinct().ToList())
                    & Builders<Reservation>.Filter.Eq(r => r.Status, "pending")).ToListAsync();

            var model = new MyBooksDashboardViewModel
            {
                FullName = user.FullName,
                HomeBranchId = user.HomeBranchId,
                HomeBranchName = branchLookup.TryGetValue(user.HomeBranchId, out var homeBranch) ? homeBranch.Name : string.Empty,
                ActiveLoans = activeLoans,
                Reservations = openReservations
                    .Select(reservation => BuildReservation(reservation, bookLookup, branchLookup, inventories, queue))
                    .ToList(),
                CompletedLoanCount = loans.Count(loan => loan.ReturnedAt is not null),
                UnreadNotificationCount = (int)await _db.Notifications
                    .CountDocumentsAsync(notification => notification.UserId == user.Id && !notification.IsRead),
                RecentActivity = BuildActivity(loans, bookLookup, reservations)
            };

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Renew(string id)
        {
            var user = await CurrentUserAsync();

            if (user is null)
            {
                return Challenge();
            }

            if (!ObjectId.TryParse(id, out var loanId))
            {
                return NotFound();
            }

            var loan = await _db.Loans
                .Find(l => l.Id == loanId && l.UserId == user.Id)
                .FirstOrDefaultAsync();

            if (loan is null)
            {
                return NotFound();
            }

            var policy = await LoadPolicyAsync();
            var now = DateTime.UtcNow;

            if (loan.ReturnedAt is not null)
            {
                TempData["MyBooksError"] = "That loan has already been returned.";
                return RedirectToAction(nameof(Index));
            }

            if (loan.DueAt < now)
            {
                TempData["MyBooksError"] = "Overdue loans cannot be renewed. Please return the book first.";
                return RedirectToAction(nameof(Index));
            }

            if (loan.RenewalCount >= policy.MaxRenewals)
            {
                TempData["MyBooksError"] = "This loan has reached its renewal limit.";
                return RedirectToAction(nameof(Index));
            }

            await _db.Loans.UpdateOneAsync(l => l.Id == loan.Id, Builders<Loan>.Update
                .Set(l => l.DueAt, loan.DueAt.AddDays(policy.LoanPeriodDays))
                .Inc(l => l.RenewalCount, 1));

            TempData["MyBooksMessage"] = "Your loan was renewed.";

            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CancelReservation(string id)
        {
            var user = await CurrentUserAsync();

            if (user is null)
            {
                return Challenge();
            }

            if (!ObjectId.TryParse(id, out var reservationId))
            {
                return NotFound();
            }

            var reservation = await _db.Reservations
                .Find(r => r.Id == reservationId && r.UserId == user.Id)
                .FirstOrDefaultAsync();

            if (reservation is null)
            {
                return NotFound();
            }

            if (reservation.PickedUpAt is not null || reservation.CancelledAt is not null)
            {
                TempData["MyBooksError"] = "That reservation is already closed.";
                return RedirectToAction(nameof(Index));
            }

            await _db.Reservations.UpdateOneAsync(r => r.Id == reservation.Id, Builders<Reservation>.Update
                .Set(r => r.Status, "cancelled")
                .Set(r => r.CancelledAt, DateTime.UtcNow)
                .Set(r => r.CancelReason, "Cancelled by patron"));

            TempData["MyBooksMessage"] = "Your reservation was cancelled.";

            return RedirectToAction(nameof(Index));
        }

        private LoanDetailViewModel BuildLoan(
            Loan loan,
            Dictionary<ObjectId, Book> books,
            Dictionary<ObjectId, Branch> branches,
            LibrarySettings policy)
        {
            var book = books.GetValueOrDefault(loan.BookId);
            var branch = branches.GetValueOrDefault(loan.BranchId);

            return new LoanDetailViewModel
            {
                Id = loan.Id,
                BookId = loan.BookId,
                BranchId = loan.BranchId,
                Title = book?.Title ?? string.Empty,
                Subtitle = book?.Subtitle ?? string.Empty,
                Authors = book?.Authors ?? new List<string>(),
                CoverUrl = book?.CoverUrl ?? string.Empty,
                Isbn13 = book?.Isbn13 ?? string.Empty,
                BranchName = branch?.Name ?? string.Empty,
                BranchAddress = branch is null ? string.Empty : FormatAddress(branch.Address),
                BranchPhone = branch?.Contact.Phone ?? string.Empty,
                CheckedOutAt = loan.CheckedOutAt,
                DueAt = loan.DueAt,
                ReturnedAt = loan.ReturnedAt,
                Status = loan.Status,
                RenewalCount = loan.RenewalCount,
                MaxRenewals = policy.MaxRenewals,
                FineAmount = loan.FineAmount
            };
        }

        private ReservationDetailViewModel BuildReservation(
            Reservation reservation,
            Dictionary<ObjectId, Book> books,
            Dictionary<ObjectId, Branch> branches,
            List<Inventory> inventories,
            List<Reservation> queue)
        {
            var book = books.GetValueOrDefault(reservation.BookId);
            var branch = branches.GetValueOrDefault(reservation.BranchId);
            var inventory = inventories.FirstOrDefault(i => i.BookId == reservation.BookId && i.BranchId == reservation.BranchId);

            var queuePosition = queue.Count(r =>
                r.BookId == reservation.BookId &&
                r.BranchId == reservation.BranchId &&
                r.Status == "pending" &&
                r.ReservedAt < reservation.ReservedAt);

            return new ReservationDetailViewModel
            {
                Id = reservation.Id,
                BookId = reservation.BookId,
                BranchId = reservation.BranchId,
                Title = book?.Title ?? string.Empty,
                Subtitle = book?.Subtitle ?? string.Empty,
                Authors = book?.Authors ?? new List<string>(),
                CoverUrl = book?.CoverUrl ?? string.Empty,
                Isbn13 = book?.Isbn13 ?? string.Empty,
                BranchName = branch?.Name ?? string.Empty,
                BranchAddress = branch is null ? string.Empty : FormatAddress(branch.Address),
                BranchPhone = branch?.Contact.Phone ?? string.Empty,
                ShelfLocation = inventory?.ShelfLocation ?? string.Empty,
                Status = reservation.Status,
                ReservedAt = reservation.ReservedAt,
                ExpiresAt = reservation.ExpiresAt,
                PickedUpAt = reservation.PickedUpAt,
                CancelledAt = reservation.CancelledAt,
                CancelReason = reservation.CancelReason,
                QueuePosition = queuePosition + 1,
                TotalCopies = inventory?.TotalCopies ?? 0,
                AvailableCount = inventory?.AvailableCount ?? 0
            };
        }

        private static List<ActivityItemViewModel> BuildActivity(
            List<Loan> loans,
            Dictionary<ObjectId, Book> books,
            List<Reservation> reservations)
        {
            var items = new List<ActivityItemViewModel>();

            foreach (var loan in loans)
            {
                var title = books.GetValueOrDefault(loan.BookId)?.Title ?? string.Empty;

                if (loan.ReturnedAt is not null)
                {
                    items.Add(new ActivityItemViewModel
                    {
                        Type = "loan",
                        Title = title,
                        Description = "Returned",
                        Status = "returned",
                        OccurredAt = loan.ReturnedAt.Value,
                        LinkUrl = string.Empty
                    });
                }
                else
                {
                    items.Add(new ActivityItemViewModel
                    {
                        Type = "loan",
                        Title = title,
                        Description = "Borrowed",
                        Status = loan.DueAt < DateTime.UtcNow ? "overdue" : "active",
                        OccurredAt = loan.CheckedOutAt,
                        DueAt = loan.DueAt,
                        LinkUrl = string.Empty
                    });
                }
            }

            foreach (var reservation in reservations)
            {
                var title = books.GetValueOrDefault(reservation.BookId)?.Title ?? string.Empty;

                if (reservation.CancelledAt is not null)
                {
                    items.Add(new ActivityItemViewModel
                    {
                        Type = "reservation",
                        Title = title,
                        Description = string.IsNullOrEmpty(reservation.CancelReason)
                            ? "Reservation cancelled"
                            : reservation.CancelReason,
                        Status = "cancelled",
                        OccurredAt = reservation.CancelledAt.Value,
                        LinkUrl = string.Empty
                    });
                }
                else if (reservation.PickedUpAt is not null)
                {
                    items.Add(new ActivityItemViewModel
                    {
                        Type = "reservation",
                        Title = title,
                        Description = "Picked up",
                        Status = "picked up",
                        OccurredAt = reservation.PickedUpAt.Value,
                        LinkUrl = string.Empty
                    });
                }
                else
                {
                    items.Add(new ActivityItemViewModel
                    {
                        Type = "reservation",
                        Title = title,
                        Description = "Reserved",
                        Status = reservation.Status,
                        OccurredAt = reservation.ReservedAt,
                        DueAt = reservation.ExpiresAt,
                        LinkUrl = string.Empty
                    });
                }
            }

            return items
                .OrderByDescending(item => item.OccurredAt)
                .Take(10)
                .ToList();
        }

        private async Task<LibrarySettings> LoadPolicyAsync()
        {
            var policy = await _db.Settings.Find(s => s.Id == "library_policy").FirstOrDefaultAsync();

            return policy ?? new LibrarySettings { LoanPeriodDays = 14, MaxRenewals = 2, ReservationHoldHours = 48 };
        }

        private async Task<ApplicationUser?> CurrentUserAsync()
        {
            var id = User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (!ObjectId.TryParse(id, out var userId))
            {
                return null;
            }

            return await _db.Users.Find(u => u.Id == userId).FirstOrDefaultAsync();
        }

        private static string FormatAddress(BranchAddress address)
        {
            return string.Join(", ", new[] { address.Street, address.District, address.City }
                .Where(part => !string.IsNullOrWhiteSpace(part)));
        }
    }
}
