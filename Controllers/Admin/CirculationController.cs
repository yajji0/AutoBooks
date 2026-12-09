using AutoBooks.Data;
using AutoBooks.Models;
using AutoBooks.Services;
using AutoBooks.ViewModels.Circulation;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Bson;
using MongoDB.Driver;
using System.Text.RegularExpressions;
using static AutoBooks.Services.UtcDate;

namespace AutoBooks.Controllers.Admin
{
    public class CirculationController : AdminControllerBase
    {
        private readonly InventoryService _inventory;
        private readonly ILogger<CirculationController> _logger;

        public CirculationController(
            MongoDBContext db,
            InventoryService inventory,
            ILogger<CirculationController> logger) : base(db)
        {
            _inventory = inventory;
            _logger = logger;
        }

        [HttpGet]
        public async Task<IActionResult> Index(string? search, int page = 1)
        {
            var model = new CirculationIndexViewModel
            {
                Search = search?.Trim() ?? string.Empty,
                Page = page < 1 ? 1 : page
            };

            var loanFilter = Builders<Loan>.Filter.Eq(l => l.ReturnedAt, (DateTime?)null);

            if (!string.IsNullOrEmpty(model.Search))
            {
                var rx = new BsonRegularExpression(Regex.Escape(model.Search), "i");

                var matchingBorrowers = await Db.Borrowers.Find(Builders<Borrower>.Filter.Or(
                        Builders<Borrower>.Filter.Regex(b => b.FullName, rx),
                        Builders<Borrower>.Filter.Regex(b => b.StudentId, rx)))
                    .Project(b => b.Id)
                    .ToListAsync();

                var matchingBooks = await Db.Books.Find(Builders<Book>.Filter.Or(
                        Builders<Book>.Filter.Regex(b => b.Title, rx),
                        Builders<Book>.Filter.Regex(b => b.Isbn13, rx)))
                    .Project(b => b.Id)
                    .ToListAsync();

                var searchParts = new List<FilterDefinition<Loan>>
                {
                    Builders<Loan>.Filter.Regex(l => l.BookTitle, rx)
                };

                if (matchingBorrowers.Count > 0)
                {
                    searchParts.Add(Builders<Loan>.Filter.In(l => l.BorrowerId, matchingBorrowers));
                }

                if (matchingBooks.Count > 0)
                {
                    searchParts.Add(Builders<Loan>.Filter.In(l => l.BookId, matchingBooks));
                }

                loanFilter &= Builders<Loan>.Filter.Or(searchParts);
            }

            model.TotalCount = (int)await Db.Loans.CountDocumentsAsync(loanFilter);

            if (model.TotalPages > 0 && model.Page > model.TotalPages)
            {
                model.Page = model.TotalPages;
            }

            var loans = await Db.Loans
                .Find(loanFilter)
                .SortBy(l => l.DueAt)
                .Skip((model.Page - 1) * model.PageSize)
                .Limit(model.PageSize)
                .ToListAsync();

            var borrowerIds = loans.Select(l => l.BorrowerId).Distinct().ToList();
            var bookIds = loans.Select(l => l.BookId).Distinct().ToList();

            var borrowers = borrowerIds.Count == 0
                ? new List<Borrower>()
                : await Db.Borrowers.Find(Builders<Borrower>.Filter.In(b => b.Id, borrowerIds)).ToListAsync();

            var books = bookIds.Count == 0
                ? new List<Book>()
                : await Db.Books.Find(Builders<Book>.Filter.In(b => b.Id, bookIds)).ToListAsync();

            var borrowerLookup = borrowers.ToDictionary(b => b.Id);
            var bookLookup = books.ToDictionary(b => b.Id);
            var now = DateTime.UtcNow;

            model.Loans = loans.Select(l =>
            {
                var borrower = borrowerLookup.GetValueOrDefault(l.BorrowerId);
                var book = bookLookup.GetValueOrDefault(l.BookId);

                return new LoanRowViewModel
                {
                    LoanId = l.Id,
                    BorrowerName = borrower?.FullName ?? "Unknown borrower",
                    StudentId = borrower?.StudentId ?? string.Empty,
                    BookTitle = book?.Title ?? l.BookTitle,
                    Isbn13 = book?.Isbn13 ?? string.Empty,
                    CheckedOutAt = l.CheckedOutAt,
                    DueAt = l.DueAt,
                    ReturnedAt = l.ReturnedAt,
                    Status = l.Status,
                    FineAmount = l.FineAmount,
                    DaysOverdue = Math.Max(0, (int)Math.Floor((now - AsUtc(l.DueAt)).TotalDays))
                };
            }).ToList();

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
            model.StudentId = BorrowerIdentity.Normalize(model.StudentId);
            // Keeps a trailing X on ISBN-10, then turns it into a 13 digit ISBN.
            model.Isbn = BookLookupService.NormalizeIsbn(model.Isbn);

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

            var borrower = await BorrowerIdentity.FindAsync(Db, model.StudentId);

            if (borrower is not null && model.CreateBorrower)
            {
                // The ID is already saved. Show the saved values and never make a second record.
                model.ExistingName = borrower.FullName;
                model.ExistingContact = borrower.Contact;
                model.ExistingCourse = borrower.Course;

                if (string.IsNullOrEmpty(model.DuplicateChoice))
                {
                    ModelState.AddModelError(nameof(model.StudentId), "This student ID already exists.");
                    return View(model);
                }

                if (model.DuplicateChoice == "update")
                {
                    var newName = (model.FullName ?? string.Empty).Trim();
                    var newCourse = (model.Course ?? string.Empty).Trim();
                    var newContact = (model.Contact ?? string.Empty).Trim();

                    await Db.Borrowers.UpdateOneAsync(b => b.Id == borrower.Id, Builders<Borrower>.Update
                        .Set(b => b.FullName, string.IsNullOrWhiteSpace(newName) ? borrower.FullName : newName)
                        .Set(b => b.Course, string.IsNullOrWhiteSpace(newCourse) ? borrower.Course : newCourse)
                        .Set(b => b.Contact, string.IsNullOrWhiteSpace(newContact) ? borrower.Contact : newContact));

                    borrower.FullName = string.IsNullOrWhiteSpace(newName) ? borrower.FullName : newName;
                    borrower.Course = string.IsNullOrWhiteSpace(newCourse) ? borrower.Course : newCourse;
                    borrower.Contact = string.IsNullOrWhiteSpace(newContact) ? borrower.Contact : newContact;
                }
            }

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
                    Status = BorrowerStatus.Active,
                    CreatedAt = now
                };

                try
                {
                    await Db.Borrowers.InsertOneAsync(borrower);
                }
                catch (MongoWriteException ex) when (ex.WriteError?.Category == ServerErrorCategory.DuplicateKey)
                {
                    // Another desk saved the same student at the same time.
                    borrower = await BorrowerIdentity.FindAsync(Db, model.StudentId);

                    if (borrower is null)
                    {
                        ModelState.AddModelError(nameof(model.StudentId), "This student ID was just saved. Search for it and try again.");
                        return View(model);
                    }

                    model.ExistingName = borrower.FullName;
                    model.ExistingContact = borrower.Contact;
                    model.ExistingCourse = borrower.Course;
                    ModelState.AddModelError(nameof(model.StudentId), "This student ID already exists.");
                    return View(model);
                }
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
                if (!string.Equals(borrower.Status, BorrowerStatus.Blocked, StringComparison.OrdinalIgnoreCase))
                {
                    await Db.Borrowers.UpdateOneAsync(
                        b => b.Id == borrower.Id,
                        Builders<Borrower>.Update.Set(b => b.Status, BorrowerStatus.Blocked));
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
                BookTitle = book.Title,
                CheckedOutAt = now,
                DueAt = now.AddDays(policy.LoanPeriodDays),
                Status = "Active",
                CheckedOutByStaff = StaffName
            };

            try
            {
                await Db.Loans.InsertOneAsync(loan);
            }
            catch (Exception ex)
            {
                // No loan row exists, so put the copy back on the shelf.
                await _inventory.ReturnAsync(inventory.Id);
                _logger.LogError(ex, "Saving the loan for book {BookId} failed.", book.Id);
                ModelState.AddModelError(string.Empty, "The loan could not be saved. The copy is back on the shelf. Please try again.");
                return View(model);
            }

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

            var fine = FinePolicy.Fine(loan.DueAt, now, policy.OverdueGraceDays, policy.FinePerDayPhp);

            if (!await _inventory.ReturnAsync(loan.InventoryId))
            {
                TempData["CirculationMessage"] = "The copy could not be put back on the shelf. Check the inventory row and try again.";
                return RedirectToAction(nameof(Index));
            }

            await Db.Loans.UpdateOneAsync(l => l.Id == loan.Id, Builders<Loan>.Update
                .Set(l => l.ReturnedAt, now)
                .Set(l => l.Status, "returned")
                .Set(l => l.FineAmount, fine)
                .Set(l => l.ReturnedByStaff, StaffName));

            // A checkout can block a borrower for overdue books. Clear the block
            // once nothing is overdue.
            var stillOverdue = await Db.Loans.Find(Builders<Loan>.Filter.And(
                    Builders<Loan>.Filter.Eq(l => l.BorrowerId, loan.BorrowerId),
                    Builders<Loan>.Filter.Eq(l => l.ReturnedAt, (DateTime?)null),
                    Builders<Loan>.Filter.Lt(l => l.DueAt, now)))
                .AnyAsync();

            if (!stillOverdue)
            {
                await Db.Borrowers.UpdateOneAsync(
                    b => b.Id == loan.BorrowerId && b.Status == BorrowerStatus.Blocked,
                    Builders<Borrower>.Update.Set(b => b.Status, BorrowerStatus.Active));
            }

            var book = await Db.Books.Find(b => b.Id == loan.BookId).FirstOrDefaultAsync();
            await WriteAuditAsync(AuditActions.Return, AuditEntities.Loan, loan.Id, $"{book?.Title ?? "Book"} returned{(fine > 0 ? $", fine {fine:0.00}" : string.Empty)}");

            TempData["CirculationMessage"] = fine > 0
                ? $"Returned. Fine: {policy.Currency} {fine:0.00}."
                : "Returned. No fine.";

            return RedirectToAction(nameof(Index));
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
    }
}
