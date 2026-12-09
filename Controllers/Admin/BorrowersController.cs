using AutoBooks.Data;
using AutoBooks.Models;
using AutoBooks.Services;
using AutoBooks.ViewModels.Borrowers;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Bson;
using MongoDB.Driver;
using System.Text.RegularExpressions;
using static AutoBooks.Services.UtcDate;

namespace AutoBooks.Controllers.Admin
{
    public class BorrowersController : AdminControllerBase
    {
        public BorrowersController(MongoDBContext db) : base(db)
        {
        }

        [HttpGet]
        public async Task<IActionResult> Index(string? search, int page = 1)
        {
            var model = new BorrowerListViewModel
            {
                Search = search?.Trim() ?? string.Empty,
                Page = page < 1 ? 1 : page
            };

            var filter = Builders<Borrower>.Filter.Empty;

            if (!string.IsNullOrEmpty(model.Search))
            {
                var rx = new BsonRegularExpression(Regex.Escape(model.Search), "i");
                filter = Builders<Borrower>.Filter.Or(
                    Builders<Borrower>.Filter.Regex(b => b.FullName, rx),
                    Builders<Borrower>.Filter.Regex(b => b.StudentId, rx));
            }

            model.TotalCount = (int)await Db.Borrowers.CountDocumentsAsync(filter);

            if (model.TotalPages > 0 && model.Page > model.TotalPages)
            {
                model.Page = model.TotalPages;
            }

            var borrowers = await Db.Borrowers
                .Find(filter)
                .SortBy(b => b.FullName)
                .Skip((model.Page - 1) * model.PageSize)
                .Limit(model.PageSize)
                .ToListAsync();

            var borrowerIds = borrowers.Select(b => b.Id).ToList();
            var activeLoans = borrowerIds.Count == 0
                ? new List<Loan>()
                : await Db.Loans.Find(Builders<Loan>.Filter.And(
                        Builders<Loan>.Filter.Eq(l => l.ReturnedAt, (DateTime?)null),
                        Builders<Loan>.Filter.In(l => l.BorrowerId, borrowerIds)))
                    .ToListAsync();

            var now = DateTime.UtcNow;

            model.Borrowers = borrowers.Select(b =>
            {
                var loans = activeLoans.Where(l => l.BorrowerId == b.Id).ToList();

                return new BorrowerRowViewModel
                {
                    Id = b.Id,
                    FullName = b.FullName,
                    StudentId = b.StudentId,
                    Course = b.Course,
                    Contact = b.Contact,
                    Status = b.Status,
                    ActiveLoans = loans.Count,
                    OverdueLoans = loans.Count(l => AsUtc(l.DueAt) < now)
                };
            }).ToList();

            return View(model);
        }

        [HttpGet]
        public IActionResult Create()
        {
            return View(new BorrowerFormViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(BorrowerFormViewModel model)
        {
            model.FullName = (model.FullName ?? string.Empty).Trim();
            model.Course = (model.Course ?? string.Empty).Trim();
            model.Contact = (model.Contact ?? string.Empty).Trim();
            model.StudentId = BorrowerIdentity.Normalize(model.StudentId);

            model.FullName = BookFormValidator.Collapse(model.FullName);
            model.Course = BookFormValidator.Collapse(model.Course);
            model.Contact = (model.Contact ?? string.Empty).Trim();
            if (model.FullName.Length < 2 || model.FullName.Length > 100 || !model.FullName.Any(char.IsLetterOrDigit))
            {
                ModelState.AddModelError(nameof(model.FullName), "Name must be 2 to 100 characters with a letter or digit.");
            }
            if (model.StudentId.Length < 3 || model.StudentId.Length > 20 || !Regex.IsMatch(model.StudentId, @"^[A-Za-z0-9\-]+$"))
            {
                ModelState.AddModelError(nameof(model.StudentId), "Student ID must be 3 to 20 letters, numbers, or dashes.");
            }
            if (!string.IsNullOrWhiteSpace(model.Contact))
            {
                var c = model.Contact;
                var okContact = (c.Length >= 7 && c.Length <= 20) || (c.Contains('@') && System.Net.Mail.MailAddress.TryCreate(c, out _));
                if (!okContact) ModelState.AddModelError(nameof(model.Contact), "Contact must be 7 to 20 characters or a valid email.");
            }
            if (model.Course.Length > 100) ModelState.AddModelError(nameof(model.Course), "Course must be at most 100 characters.");

            if (string.IsNullOrWhiteSpace(model.StudentId))
            {
                ModelState.AddModelError(nameof(model.StudentId), "A student ID is required.");
                return View(model);
            }

            var existing = await BorrowerIdentity.FindAsync(Db, model.StudentId);

            if (existing is not null)
            {
                ShowExisting(model, existing);

                if (model.Action == "update")
                {
                    await Db.Borrowers.UpdateOneAsync(b => b.Id == existing.Id, Builders<Borrower>.Update
                        .Set(b => b.StudentId, model.StudentId)
                        .Set(b => b.FullName, string.IsNullOrWhiteSpace(model.FullName) ? existing.FullName : model.FullName)
                        .Set(b => b.Course, string.IsNullOrWhiteSpace(model.Course) ? existing.Course : model.Course)
                        .Set(b => b.Contact, string.IsNullOrWhiteSpace(model.Contact) ? existing.Contact : model.Contact));

                    TempData["BorrowerMessage"] = $"Student ID {model.StudentId} updated. No second record was made.";
                    return RedirectToAction(nameof(Index));
                }

                if (model.Action == "keep")
                {
                    TempData["BorrowerMessage"] = $"Student ID {model.StudentId} already exists. The saved record was kept.";
                    return RedirectToAction(nameof(Index));
                }

                ModelState.AddModelError(nameof(model.StudentId), "This student ID already exists.");
                return View(model);
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            try
            {
                await Db.Borrowers.InsertOneAsync(new Borrower
                {
                    FullName = model.FullName,
                    StudentId = model.StudentId,
                    Course = model.Course,
                    Contact = model.Contact,
                    Status = BorrowerStatus.Normalize(model.Status),
                    CreatedAt = DateTime.UtcNow
                });
            }
            catch (MongoWriteException ex) when (ex.WriteError?.Category == ServerErrorCategory.DuplicateKey)
            {
                var saved = await BorrowerIdentity.FindAsync(Db, model.StudentId);

                if (saved is not null)
                {
                    ShowExisting(model, saved);
                }

                ModelState.AddModelError(nameof(model.StudentId), "This student ID already exists.");
                return View(model);
            }

            await WriteAuditAsync(
                AuditActions.Add,
                AuditEntities.Borrower,
                null,
                $"Added borrower {model.FullName} ({model.StudentId})");

            TempData["BorrowerMessage"] = "Borrower added.";

            return RedirectToAction(nameof(Index));
        }

        private static void ShowExisting(BorrowerFormViewModel model, Borrower borrower)
        {
            model.ExistingName = borrower.FullName;
            model.ExistingContact = borrower.Contact;
            model.ExistingCourse = borrower.Course;
        }

        [HttpGet]
        public async Task<IActionResult> Edit(string id)
        {
            if (!ObjectId.TryParse(id, out var borrowerId))
            {
                return NotFound();
            }

            var borrower = await Db.Borrowers.Find(b => b.Id == borrowerId).FirstOrDefaultAsync();

            if (borrower is null)
            {
                return NotFound();
            }

            return View(new BorrowerFormViewModel
            {
                Id = borrower.Id.ToString(),
                FullName = borrower.FullName,
                StudentId = borrower.StudentId,
                Course = borrower.Course,
                Contact = borrower.Contact,
                Status = borrower.Status
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(BorrowerFormViewModel model)
        {
            if (!ObjectId.TryParse(model.Id, out var borrowerId))
            {
                return NotFound();
            }

            var borrower = await Db.Borrowers.Find(b => b.Id == borrowerId).FirstOrDefaultAsync();

            if (borrower is null)
            {
                return NotFound();
            }

            model.FullName = (model.FullName ?? string.Empty).Trim();
            model.StudentId = BorrowerIdentity.Normalize(model.StudentId);

            // Trim and collapse spaces; reject symbol-only names and bad contact.
            model.FullName = BookFormValidator.Collapse(model.FullName);
            model.Course = BookFormValidator.Collapse(model.Course);
            model.Contact = (model.Contact ?? string.Empty).Trim();
            if (model.FullName.Length < 2 || model.FullName.Length > 100 || !model.FullName.Any(char.IsLetterOrDigit))
            {
                ModelState.AddModelError(nameof(model.FullName), "Name must be 2 to 100 characters with a letter or digit.");
            }
            if (model.StudentId.Length < 3 || model.StudentId.Length > 20 || !Regex.IsMatch(model.StudentId, @"^[A-Za-z0-9\-]+$"))
            {
                ModelState.AddModelError(nameof(model.StudentId), "Student ID must be 3 to 20 letters, numbers, or dashes.");
            }
            if (!string.IsNullOrWhiteSpace(model.Contact))
            {
                var c = model.Contact;
                var okContact = (c.Length >= 7 && c.Length <= 20) || (c.Contains('@') && System.Net.Mail.MailAddress.TryCreate(c, out _));
                if (!okContact) ModelState.AddModelError(nameof(model.Contact), "Contact must be 7 to 20 characters or a valid email.");
            }
            if (model.Course.Length > 100) ModelState.AddModelError(nameof(model.Course), "Course must be at most 100 characters.");


            if (string.IsNullOrWhiteSpace(model.StudentId))
            {
                ModelState.AddModelError(nameof(model.StudentId), "A student ID is required.");
            }

            var sameId = await BorrowerIdentity.FindAsync(Db, model.StudentId);

            if (sameId is not null && sameId.Id != borrowerId)
            {
                ModelState.AddModelError(nameof(model.StudentId), "That student ID is already registered.");
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            await Db.Borrowers.UpdateOneAsync(b => b.Id == borrowerId, Builders<Borrower>.Update
                .Set(b => b.FullName, model.FullName)
                .Set(b => b.StudentId, model.StudentId)
                .Set(b => b.Course, (model.Course ?? string.Empty).Trim())
                .Set(b => b.Contact, (model.Contact ?? string.Empty).Trim())
                .Set(b => b.Status, BorrowerStatus.Normalize(model.Status)));

            await WriteAuditAsync(
                AuditActions.Update,
                AuditEntities.Borrower,
                borrower.Id,
                $"Updated borrower {model.FullName} ({model.StudentId})");

            TempData["BorrowerMessage"] = "Borrower updated.";

            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        public async Task<IActionResult> Details(string id)
        {
            if (!ObjectId.TryParse(id, out var borrowerId))
            {
                return NotFound();
            }

            var borrower = await Db.Borrowers.Find(b => b.Id == borrowerId).FirstOrDefaultAsync();

            if (borrower is null)
            {
                return NotFound();
            }

            var loans = await Db.Loans.Find(l => l.BorrowerId == borrowerId).SortByDescending(l => l.CheckedOutAt).ToListAsync();
            var bookIds = loans.Select(l => l.BookId).Distinct().ToList();
            var books = await Db.Books.Find(Builders<Book>.Filter.In(b => b.Id, bookIds)).ToListAsync();
            var bookLookup = books.ToDictionary(b => b.Id);
            var now = DateTime.UtcNow;

            var model = new BorrowerDetailsViewModel
            {
                Id = borrower.Id,
                FullName = borrower.FullName,
                StudentId = borrower.StudentId,
                Course = borrower.Course,
                Contact = borrower.Contact,
                Status = borrower.Status,
                ActiveLoans = loans.Count(l => l.ReturnedAt == null),
                OverdueLoans = loans.Count(l => l.ReturnedAt == null && AsUtc(l.DueAt) < now),
                Loans = loans.Select(l => new BorrowerLoanRowViewModel
                {
                    LoanId = l.Id,
                    BookTitle = bookLookup.GetValueOrDefault(l.BookId)?.Title ?? l.BookTitle,
                    CheckedOutAt = l.CheckedOutAt,
                    DueAt = l.DueAt,
                    ReturnedAt = l.ReturnedAt,
                    Status = l.ReturnedAt != null ? "returned" : l.Status,
                    FineAmount = l.FineAmount,
                    DaysOverdue = l.ReturnedAt == null ? Math.Max(0, (int)Math.Floor((now - AsUtc(l.DueAt)).TotalDays)) : 0
                }).ToList()
            };

            return View(model);
        }
    }
}
