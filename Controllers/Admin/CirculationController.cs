using AutoBooks.Data;
using AutoBooks.Models;
using AutoBooks.Services;
using AutoBooks.ViewModels.Circulation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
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
        private readonly FormTokenService _tokens;

        public CirculationController(
            MongoDBContext db,
            InventoryService inventory,
            ILogger<CirculationController> logger,
            FormTokenService tokens) : base(db)
        {
            _inventory = inventory;
            _logger = logger;
            _tokens = tokens;
        }

        private async Task<List<string>> CourseOptionsAsync()
        {
            var existing = await Db.Borrowers.DistinctAsync(b => b.Course, Builders<Borrower>.Filter.Ne(b => b.Course, string.Empty));
            var list = Courses.Starter.ToList();
            foreach (var c in await existing.ToListAsync())
                if (!string.IsNullOrWhiteSpace(c) && !list.Contains(c, StringComparer.OrdinalIgnoreCase)) list.Add(c.Trim());
            return list;
        }

        [HttpGet]
        [EnableRateLimiting("staff-search")]
        public async Task<IActionResult> Index(string? search, int page = 1)
        {
            await OverdueMarker.MarkIfDueAsync(Db);
            var policy = await LibraryPolicy.GetAsync(Db);
            var model = new CirculationIndexViewModel
            {
                Search = SearchLimits.Cap(search),
                Page = SearchLimits.CapPage(page),
                PolicyLine = $"Loan period {policy.LoanPeriodDays} days \u00b7 Max {policy.MaxActiveLoans} loans \u00b7 Fine per day {policy.Currency} {policy.FinePerDayPhp:0.00}",
                FormToken = await _tokens.IssueAsync()
            };

            var loanFilter = Builders<Loan>.Filter.Eq(l => l.ReturnedAt, (DateTime?)null);

            if (!string.IsNullOrEmpty(model.Search))
            {
                var rx = new BsonRegularExpression(Regex.Escape(model.Search), "i");

                var borrowerFilter = Builders<Borrower>.Filter.Or(
                        Builders<Borrower>.Filter.Regex(b => b.FullName, rx),
                        Builders<Borrower>.Filter.Regex(b => b.StudentId, rx));
                borrowerFilter &= Builders<Borrower>.Filter.Ne(b => b.IsArchived, true);
                var matchingBorrowers = await Db.Borrowers.Find(borrowerFilter)
                    .Project(b => b.Id)
                    .ToListAsync();

                var bookFilter = Builders<Book>.Filter.Or(
                        Builders<Book>.Filter.Regex(b => b.Title, rx),
                        Builders<Book>.Filter.Regex(b => b.Isbn13, rx));
                bookFilter &= Builders<Book>.Filter.Ne(b => b.IsArchived, true);
                var matchingBooks = await Db.Books.Find(bookFilter)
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

            foreach (var loan in model.Loans)
                loan.FormToken = await _tokens.IssueAsync();

            return await PartialHelper.PartialOrView(this, "_LoansResults", model);
        }

        [HttpGet]
        public async Task<IActionResult> Checkout()
        {
            return View(new CheckoutViewModel { FormToken = await _tokens.IssueAsync(), CourseOptions = await CourseOptionsAsync() });
        }

        // Title/author/ISBN suggestions for the checkout book field (max 8).
        [HttpGet]
        [EnableRateLimiting("staff-search")]
        public async Task<IActionResult> BookSuggestions(string? q)
        {
            var text = SearchLimits.Cap(q);
            if (text.Length < 2) return Json(new List<object>());
            var rx = new BsonRegularExpression(Regex.Escape(text), "i");
            var filter = Builders<Book>.Filter.And(
                Builders<Book>.Filter.Ne(b => b.IsArchived, true),
                Builders<Book>.Filter.Or(
                    Builders<Book>.Filter.Regex(b => b.Title, rx),
                    Builders<Book>.Filter.AnyStringIn(b => b.Authors, rx),
                    Builders<Book>.Filter.Regex(b => b.Isbn13, rx),
                    Builders<Book>.Filter.Regex(b => b.Isbn10, rx)));
            var books = await Db.Books.Find(filter).Limit(8).ToListAsync();
            var invs = books.Count == 0 ? new List<Inventory>()
                : await Db.Inventories.Find(i => books.Select(b => b.Id).Contains(i.BookId) && !i.IsArchived).ToListAsync();
            var result = books.Select(b =>
            {
                var copies = invs.Where(i => i.BookId == b.Id).ToList();
                var available = copies.Sum(i => i.AvailableCount);
                var total = copies.Sum(i => i.TotalCopies);
                return new
                {
                    id = b.Id.ToString(),
                    title = b.Title,
                    authors = string.Join(", ", b.Authors),
                    isbn = b.Isbn13,
                    coverUrl = CoverUrl.ForList(b.CoverUrl),
                    available,
                    total,
                    availability = total <= 0 ? "Not in stock" : available > 0 ? $"{available} of {total} available" : "No copies available"
                };
            }).ToList();
            return Json(result);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Checkout(CheckoutViewModel model)
        {
            if (!await _tokens.TryConsumeAsync(model.FormToken))
            {
                TempData["CirculationMessage"] = "This was already done.";
                return RedirectToAction(nameof(Index));
            }
            model.FormToken = await _tokens.IssueAsync();
            model.CourseOptions = await CourseOptionsAsync();

            model.StudentId = StudentId.Clean(model.StudentId);
            // Accept ISBN, title, or author. A picked suggestion gives the book id.
            if (!string.IsNullOrWhiteSpace(model.SelectedBookId) && ObjectId.TryParse(model.SelectedBookId, out var pickedId))
            {
                var picked = await Db.Books.Find(b => b.Id == pickedId).FirstOrDefaultAsync();
                if (picked is not null) { model.Isbn = picked.Isbn13; model.BookTitle = picked.Title; }
            }
            else if (!IsbnValidator.IsValid(model.Isbn))
            {
                var rx = new BsonRegularExpression(Regex.Escape((model.Isbn ?? string.Empty).Trim()), "i");
                var byText = await Db.Books.Find(Builders<Book>.Filter.And(
                    Builders<Book>.Filter.Ne(b => b.IsArchived, true),
                    Builders<Book>.Filter.Or(
                        Builders<Book>.Filter.Regex(b => b.Title, rx),
                        Builders<Book>.Filter.AnyStringIn(b => b.Authors, rx)))).FirstOrDefaultAsync();
                if (byText is not null) { model.Isbn = byText.Isbn13; model.BookTitle = byText.Title; }
                else ModelState.AddModelError(nameof(model.Isbn), IsbnValidator.InvalidMessage);
            }
            model.Isbn = BookLookupService.NormalizeIsbn(model.Isbn);

            if (string.IsNullOrWhiteSpace(model.StudentId))
            {
                ModelState.AddModelError(nameof(model.StudentId), "Enter the borrower's student ID.");
            }
            else if (!StudentId.IsValid(model.StudentId))
            {
                ModelState.AddModelError(nameof(model.StudentId), StudentId.ErrorMessage);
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
            if (borrower is not null && borrower.IsArchived)
            {
                borrower = null;
                ModelState.AddModelError(nameof(model.StudentId), "That student ID belongs to an archived borrower. Restore it in Borrowers first.");
                return View(model);
            }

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
                    var newName = PersonName.Clean(model.FullName);
                    var newCourse = (model.Course ?? string.Empty).Trim();

                    if (!string.IsNullOrEmpty(newName) && !PersonName.IsValid(newName))
                    {
                        ModelState.AddModelError(nameof(model.FullName), PersonName.Message);
                        return View(model);
                    }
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

                if (!PersonName.IsValid(model.FullName))
                {
                    ModelState.AddModelError(nameof(model.FullName), PersonName.Message);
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
                        Builders<Borrower>.Update
                            .Set(b => b.Status, BorrowerStatus.Blocked)
                            .Set(b => b.BlockedReason, BlockReasons.OverdueAuto));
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
                Builders<Book>.Filter.And(
                    Builders<Book>.Filter.Ne(b => b.IsArchived, true),
                    Builders<Book>.Filter.Or(
                        Builders<Book>.Filter.Eq(b => b.Isbn13, model.Isbn),
                        Builders<Book>.Filter.Eq(b => b.Isbn10, model.Isbn)))).FirstOrDefaultAsync();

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
                await _inventory.ReturnAsync(inventory.Id);
                var reference = "AB-" + Guid.NewGuid().ToString("N")[..4].ToUpperInvariant();
                _logger.LogError(ex, "Saving the loan for book {BookId} failed. Reference: {Reference}", book.Id, reference);
                ModelState.AddModelError(string.Empty, $"Could not save the loan. The database did not respond. The copy is back on the shelf. Please try again. Reference: {reference}");
                return View(model);
            }

            await WriteAuditAsync(AuditActions.Checkout, AuditEntities.Loan, loan.Id, $"{book.Title} -> {borrower.FullName}");

            TempData["CirculationMessage"] = $"\"{book.Title}\" checked out to {borrower.FullName}. Due {PhilippineTime.FromUtc(loan.DueAt):MMM d, yyyy}.";

            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        [EnableRateLimiting("staff-search")]
        public async Task<IActionResult> Return(string? isbn, string? query)
        {
            var q = SearchLimits.Cap(query ?? isbn);
            var model = new ReturnViewModel { Isbn = isbn ?? string.Empty, Query = q, FormToken = await _tokens.IssueAsync() };

            if (!string.IsNullOrWhiteSpace(q))
            {
                model.Matches = await FindActiveLoansForQueryAsync(q);
                foreach (var match in model.Matches)
                    match.FormToken = await _tokens.IssueAsync();
            }

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [ActionName("ReturnLoan")]
        public async Task<IActionResult> Return(string loanId, string? isbn, string? formToken)
        {
            if (!await _tokens.TryConsumeAsync(formToken))
            {
                TempData["CirculationMessage"] = "This was already done.";
                return RedirectToAction(nameof(Index));
            }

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


            var stillOverdue = await Db.Loans.Find(Builders<Loan>.Filter.And(
                    Builders<Loan>.Filter.Eq(l => l.BorrowerId, loan.BorrowerId),
                    Builders<Loan>.Filter.Eq(l => l.ReturnedAt, (DateTime?)null),
                    Builders<Loan>.Filter.Lt(l => l.DueAt, now)))
                .AnyAsync();

            if (!stillOverdue)
            {
                await Db.Borrowers.UpdateOneAsync(
                    b => b.Id == loan.BorrowerId && b.Status == BorrowerStatus.Blocked,
                    Builders<Borrower>.Update
                        .Set(b => b.Status, BorrowerStatus.Active)
                        .Set(b => b.BlockedReason, (string?)null));
            }

            var book = await Db.Books.Find(b => b.Id == loan.BookId).FirstOrDefaultAsync();
            await WriteAuditAsync(AuditActions.Return, AuditEntities.Loan, loan.Id, $"{book?.Title ?? "Book"} returned{(fine > 0 ? $", fine {fine:0.00}" : string.Empty)}");

            TempData["CirculationMessage"] = fine > 0
                ? $"Returned. Fine: {policy.Currency} {fine:0.00}."
                : "Returned. No fine.";

            return RedirectToAction(nameof(Index));
        }

        private async Task<List<LoanRowViewModel>> FindActiveLoansForIsbnAsync(string isbn) => await FindActiveLoansForQueryAsync(isbn);

        // Find active loans by ISBN, book title, or borrower name / student ID.
        private async Task<List<LoanRowViewModel>> FindActiveLoansForQueryAsync(string query)
        {
            var text = SearchLimits.Cap(query);
            if (string.IsNullOrWhiteSpace(text)) return new List<LoanRowViewModel>();
            var rx = new BsonRegularExpression(Regex.Escape(text), "i");
            var clean = new string(text.Where(char.IsDigit).ToArray());

            var borrowerFilter = Builders<Borrower>.Filter.Or(
                Builders<Borrower>.Filter.Regex(b => b.FullName, rx),
                Builders<Borrower>.Filter.Regex(b => b.StudentId, rx));
            borrowerFilter &= Builders<Borrower>.Filter.Ne(b => b.IsArchived, true);
            var borrowerIds = await Db.Borrowers.Find(borrowerFilter).Project(b => b.Id).ToListAsync();

            var bookFilter = Builders<Book>.Filter.Or(
                Builders<Book>.Filter.Regex(b => b.Title, rx),
                Builders<Book>.Filter.Regex(b => b.Isbn13, text),
                Builders<Book>.Filter.Regex(b => b.Isbn10, text));
            if (clean.Length == 10 || clean.Length == 13)
                bookFilter = Builders<Book>.Filter.Or(bookFilter,
                    Builders<Book>.Filter.Eq(b => b.Isbn13, clean),
                    Builders<Book>.Filter.Eq(b => b.Isbn10, clean));
            bookFilter &= Builders<Book>.Filter.Ne(b => b.IsArchived, true);
            var bookIds = await Db.Books.Find(bookFilter).Project(b => b.Id).ToListAsync();

            var loanFilter = Builders<Loan>.Filter.And(
                Builders<Loan>.Filter.Eq(l => l.ReturnedAt, (DateTime?)null),
                Builders<Loan>.Filter.Or(
                    Builders<Loan>.Filter.Regex(l => l.BookTitle, rx),
                    Builders<Loan>.Filter.In(l => l.BookId, bookIds),
                    Builders<Loan>.Filter.In(l => l.BorrowerId, borrowerIds)));
            var loans = await Db.Loans.Find(loanFilter).ToListAsync();

            var borrowers = loans.Select(l => l.BorrowerId).Distinct().ToList();
            var borrowerLookup = borrowers.Count == 0 ? new Dictionary<ObjectId, Borrower>()
                : (await Db.Borrowers.Find(Builders<Borrower>.Filter.In(b => b.Id, borrowers)).ToListAsync()).ToDictionary(b => b.Id);
            var loanBookIds = loans.Select(l => l.BookId).Distinct().ToList();
            var bookLookup = loanBookIds.Count == 0 ? new Dictionary<ObjectId, Book>()
                : (await Db.Books.Find(Builders<Book>.Filter.In(b => b.Id, loanBookIds)).ToListAsync()).ToDictionary(b => b.Id);
            var now = DateTime.UtcNow;

            return loans.Select(l =>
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
                    Status = l.Status,
                    DaysOverdue = Math.Max(0, (int)Math.Floor((now - AsUtc(l.DueAt)).TotalDays))
                };
            }).ToList();
        }
    }
}
