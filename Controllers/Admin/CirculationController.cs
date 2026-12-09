using AutoBooks.Data;
using AutoBooks.Models;
using AutoBooks.Services;
using AutoBooks.ViewModels.Circulation;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Bson;
using MongoDB.Driver;
using System.Text.RegularExpressions;

namespace AutoBooks.Controllers.Admin
{
    public class CirculationController : AdminControllerBase
    {
        private readonly InventoryService _inventory;

        public CirculationController(MongoDBContext db, InventoryService inventory) : base(db)
        {
            _inventory = inventory;
        }

        [HttpGet]
        public async Task<IActionResult> Index(string? search)
        {
            var model = new CirculationIndexViewModel { Search = search?.Trim() ?? string.Empty };

            var loans = await Db.Loans.Find(l => l.ReturnedAt == null).SortBy(l => l.DueAt).ToListAsync();
            var borrowers = await Db.Borrowers.Find(_ => true).ToListAsync();
            var books = await Db.Books.Find(_ => true).ToListAsync();
            var borrowerLookup = borrowers.ToDictionary(b => b.Id);
            var bookLookup = books.ToDictionary(b => b.Id);
            var now = DateTime.UtcNow;

            var rows = loans.Select(l =>
            {
                var borrower = borrowerLookup.GetValueOrDefault(l.BorrowerId);
                var book = bookLookup.GetValueOrDefault(l.BookId);

                return new LoanRowViewModel
                {
                    LoanId = l.Id,
                    BorrowerName = borrower?.FullName ?? "Unknown borrower",
                    StudentId = borrower?.StudentId ?? string.Empty,
                    BookTitle = book?.Title ?? string.Empty,
                    Isbn13 = book?.Isbn13 ?? string.Empty,
                    CheckedOutAt = l.CheckedOutAt,
                    DueAt = l.DueAt,
                    ReturnedAt = l.ReturnedAt,
                    Status = l.Status,
                    FineAmount = l.FineAmount,
                    DaysOverdue = Math.Max(0, (int)Math.Floor((now - AsUtc(l.DueAt)).TotalDays))
                };
            }).ToList();

            if (!string.IsNullOrEmpty(model.Search))
            {
                var pattern = new Regex(Regex.Escape(model.Search), RegexOptions.IgnoreCase);
                rows = rows.Where(r =>
                    pattern.IsMatch(r.BorrowerName) ||
                    pattern.IsMatch(r.StudentId) ||
                    pattern.IsMatch(r.BookTitle) ||
                    pattern.IsMatch(r.Isbn13)).ToList();
            }

            model.Loans = rows;

            return View(model);
        }

        [HttpGet]
        public IActionResult Checkout()
        {
            return View(new CheckoutViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Checkout(CheckoutViewModel model)
        {
            model.StudentId = (model.StudentId ?? string.Empty).Trim();
            model.Isbn = new string((model.Isbn ?? string.Empty).Where(char.IsDigit).ToArray());

            if (string.IsNullOrWhiteSpace(model.StudentId))
            {
                ModelState.AddModelError(nameof(model.StudentId), "Enter the borrower's student ID.");
            }

            if (model.Isbn.Length != 10 && model.Isbn.Length != 13)
            {
                ModelState.AddModelError(nameof(model.Isbn), "Enter a 10 or 13 digit ISBN.");
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var now = DateTime.UtcNow;
            var policy = await LibraryPolicy.GetAsync(Db);

            var borrower = await FindBorrowerAsync(model.StudentId);

            if (borrower is null && model.CreateBorrower)
            {
                if (string.IsNullOrWhiteSpace(model.FullName))
                {
                    ModelState.AddModelError(nameof(model.FullName), "Enter the borrower's full name.");
                    return View(model);
                }

                borrower = new Borrower
                {
                    FullName = (model.FullName ?? string.Empty).Trim(),
                    StudentId = model.StudentId,
                    Course = (model.Course ?? string.Empty).Trim(),
                    Contact = (model.Contact ?? string.Empty).Trim(),
                    Status = "Active",
                    CreatedAt = now
                };

                await Db.Borrowers.InsertOneAsync(borrower);
            }

            if (borrower is null)
            {
                ModelState.AddModelError(nameof(model.StudentId), "No borrower with that student ID. Tick \"new borrower\" to add one.");
                return View(model);
            }

            var activeLoans = await Db.Loans
                .Find(Builders<Loan>.Filter.And(
                    Builders<Loan>.Filter.Eq(l => l.BorrowerId, borrower.Id),
                    Builders<Loan>.Filter.Eq(l => l.ReturnedAt, (DateTime?)null)))
                .ToListAsync();

            var hasOverdue = activeLoans.Any(l => AsUtc(l.DueAt) < now);

            if (hasOverdue)
            {
                if (!string.Equals(borrower.Status, "blocked", StringComparison.OrdinalIgnoreCase))
                {
                    await Db.Borrowers.UpdateOneAsync(
                        b => b.Id == borrower.Id,
                        Builders<Borrower>.Update.Set(b => b.Status, "blocked"));
                }

                ModelState.AddModelError(string.Empty, "This borrower has overdue items and cannot borrow more until they are returned.");
                return View(model);
            }

            if (!string.Equals(borrower.Status, "Active", StringComparison.OrdinalIgnoreCase))
            {
                ModelState.AddModelError(string.Empty, "This borrower is blocked. Set their status back to active in Borrowers first.");
                return View(model);
            }

            if (activeLoans.Count >= policy.MaxActiveLoans)
            {
                ModelState.AddModelError(string.Empty, $"This borrower already has {activeLoans.Count} books. The limit is {policy.MaxActiveLoans}.");
                return View(model);
            }

            var book = await Db.Books.Find(
                Builders<Book>.Filter.Or(
                    Builders<Book>.Filter.Eq(b => b.Isbn13, model.Isbn),
                    Builders<Book>.Filter.Eq(b => b.Isbn10, model.Isbn))).FirstOrDefaultAsync();

            if (book is null)
            {
                ModelState.AddModelError(nameof(model.Isbn), "No book with that ISBN in the catalogue.");
                return View(model);
            }

            var inventory = await _inventory.GetByBookAsync(book.Id);

            if (inventory is null || inventory.AvailableCount < 1)
            {
                ModelState.AddModelError(nameof(model.Isbn), "No copies of that book are on the shelf.");
                return View(model);
            }

            var taken = await _inventory.CheckOutAsync(inventory.Id);

            if (!taken)
            {
                ModelState.AddModelError(nameof(model.Isbn), "Another staff member just took the last copy. Try again.");
                return View(model);
            }

            var loan = new Loan
            {
                BorrowerId = borrower.Id,
                InventoryId = inventory.Id,
                BookId = book.Id,
                CheckedOutAt = now,
                DueAt = now.AddDays(policy.LoanPeriodDays),
                Status = "Active",
                CheckedOutByStaff = StaffName
            };

            await Db.Loans.InsertOneAsync(loan);
            await WriteAuditAsync(AuditActions.Checkout, AuditEntities.Loan, loan.Id, $"{book.Title} -> {borrower.FullName}");

            TempData["CirculationMessage"] = $"\"{book.Title}\" checked out to {borrower.FullName}. Due {loan.DueAt.ToLocalTime():MMM d, yyyy}.";

            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        public async Task<IActionResult> Return(string? isbn)
        {
            var model = new ReturnViewModel { Isbn = isbn ?? string.Empty };

            if (!string.IsNullOrWhiteSpace(model.Isbn))
            {
                model.Matches = await FindActiveLoansForIsbnAsync(model.Isbn);
            }

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Return(string loanId, string? isbn)
        {
            if (!ObjectId.TryParse(loanId, out var loanObjectId))
            {
                return NotFound();
            }

            var loan = await Db.Loans.Find(l => l.Id == loanObjectId).FirstOrDefaultAsync();

            if (loan is null || loan.ReturnedAt != null)
            {
                TempData["CirculationMessage"] = "That loan is already closed.";
                return RedirectToAction(nameof(Index));
            }

            var now = DateTime.UtcNow;
            var policy = await LibraryPolicy.GetAsync(Db);

            var daysLate = (int)Math.Floor((now - AsUtc(loan.DueAt)).TotalDays);
            var fineDays = Math.Max(0, daysLate - policy.OverdueGraceDays);
            var fine = fineDays * policy.FinePerDayPhp;

            await _inventory.ReturnAsync(loan.InventoryId);

            await Db.Loans.UpdateOneAsync(l => l.Id == loan.Id, Builders<Loan>.Update
                .Set(l => l.ReturnedAt, now)
                .Set(l => l.Status, "returned")
                .Set(l => l.FineAmount, fine)
                .Set(l => l.ReturnedByStaff, StaffName));

            var book = await Db.Books.Find(b => b.Id == loan.BookId).FirstOrDefaultAsync();
            await WriteAuditAsync(AuditActions.Return, AuditEntities.Loan, loan.Id, $"{book?.Title ?? "Book"} returned{(fine > 0 ? $", fine {fine:0.00}" : string.Empty)}");

            TempData["CirculationMessage"] = fine > 0
                ? $"Returned. Fine: {policy.Currency} {fine:0.00}."
                : "Returned. No fine.";

            return RedirectToAction(nameof(Index));
        }

        private async Task<Borrower?> FindBorrowerAsync(string studentId)
        {
            var rx = new BsonRegularExpression("^" + Regex.Escape(studentId) + "$", "i");
            return await Db.Borrowers.Find(Builders<Borrower>.Filter.Regex(b => b.StudentId, rx)).FirstOrDefaultAsync();
        }

        private async Task<List<LoanRowViewModel>> FindActiveLoansForIsbnAsync(string isbn)
        {
            var clean = new string(isbn.Where(char.IsDigit).ToArray());

            if (clean.Length != 10 && clean.Length != 13)
            {
                return new List<LoanRowViewModel>();
            }

            var book = await Db.Books.Find(
                Builders<Book>.Filter.Or(
                    Builders<Book>.Filter.Eq(b => b.Isbn13, clean),
                    Builders<Book>.Filter.Eq(b => b.Isbn10, clean))).FirstOrDefaultAsync();

            if (book is null)
            {
                return new List<LoanRowViewModel>();
            }

            var loans = await Db.Loans.Find(l => l.BookId == book.Id && l.ReturnedAt == null).ToListAsync();
            var borrowers = await Db.Borrowers.Find(_ => true).ToListAsync();
            var borrowerLookup = borrowers.ToDictionary(b => b.Id);
            var now = DateTime.UtcNow;

            return loans.Select(l =>
            {
                var borrower = borrowerLookup.GetValueOrDefault(l.BorrowerId);

                return new LoanRowViewModel
                {
                    LoanId = l.Id,
                    BorrowerName = borrower?.FullName ?? "Unknown borrower",
                    StudentId = borrower?.StudentId ?? string.Empty,
                    BookTitle = book.Title,
                    Isbn13 = book.Isbn13,
                    CheckedOutAt = l.CheckedOutAt,
                    DueAt = l.DueAt,
                    Status = l.Status,
                    DaysOverdue = Math.Max(0, (int)Math.Floor((now - AsUtc(l.DueAt)).TotalDays))
                };
            }).ToList();
        }

        private static DateTime AsUtc(DateTime value) =>
            value.Kind == DateTimeKind.Utc ? value : DateTime.SpecifyKind(value, DateTimeKind.Utc);
    }
}
