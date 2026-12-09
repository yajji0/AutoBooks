using AutoBooks.Data;
using AutoBooks.Models;
using AutoBooks.ViewModels.Borrowers;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Bson;
using MongoDB.Driver;
using System.Text.RegularExpressions;

namespace AutoBooks.Controllers.Admin
{
    public class BorrowersController : AdminControllerBase
    {
        public BorrowersController(MongoDBContext db) : base(db)
        {
        }

        [HttpGet]
        public async Task<IActionResult> Index(string? search)
        {
            var model = new BorrowerListViewModel { Search = search?.Trim() ?? string.Empty };

            var filter = Builders<Borrower>.Filter.Empty;

            if (!string.IsNullOrEmpty(model.Search))
            {
                var rx = new BsonRegularExpression(Regex.Escape(model.Search), "i");
                filter = Builders<Borrower>.Filter.Or(
                    Builders<Borrower>.Filter.Regex(b => b.FullName, rx),
                    Builders<Borrower>.Filter.Regex(b => b.StudentId, rx));
            }

            var borrowers = await Db.Borrowers.Find(filter).SortBy(b => b.FullName).ToListAsync();
            var activeLoans = await Db.Loans.Find(l => l.ReturnedAt == null).ToListAsync();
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
            model.StudentId = (model.StudentId ?? string.Empty).Trim();

            if (string.IsNullOrWhiteSpace(model.StudentId))
            {
                ModelState.AddModelError(nameof(model.StudentId), "A student ID is required.");
            }

            if (await StudentIdExistsAsync(model.StudentId, ObjectId.Empty))
            {
                ModelState.AddModelError(nameof(model.StudentId), "That student ID is already registered.");
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            await Db.Borrowers.InsertOneAsync(new Borrower
            {
                FullName = model.FullName,
                StudentId = model.StudentId,
                Course = (model.Course ?? string.Empty).Trim(),
                Contact = (model.Contact ?? string.Empty).Trim(),
                Status = string.IsNullOrWhiteSpace(model.Status) ? "Active" : model.Status,
                CreatedAt = DateTime.UtcNow
            });

            TempData["BorrowerMessage"] = "Borrower added.";

            return RedirectToAction(nameof(Index));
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
            model.StudentId = (model.StudentId ?? string.Empty).Trim();

            if (string.IsNullOrWhiteSpace(model.StudentId))
            {
                ModelState.AddModelError(nameof(model.StudentId), "A student ID is required.");
            }

            if (await StudentIdExistsAsync(model.StudentId, borrowerId))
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
                .Set(b => b.Status, string.IsNullOrWhiteSpace(model.Status) ? "Active" : model.Status));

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
                    BookTitle = bookLookup.GetValueOrDefault(l.BookId)?.Title ?? string.Empty,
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

        private async Task<bool> StudentIdExistsAsync(string studentId, ObjectId excludeId)
        {
            var rx = new BsonRegularExpression("^" + Regex.Escape(studentId) + "$", "i");
            var filter = Builders<Borrower>.Filter.Regex(b => b.StudentId, rx);

            if (excludeId != ObjectId.Empty)
            {
                filter = Builders<Borrower>.Filter.And(filter, Builders<Borrower>.Filter.Ne(b => b.Id, excludeId));
            }

            return await Db.Borrowers.Find(filter).AnyAsync();
        }

        private static DateTime AsUtc(DateTime value) =>
            value.Kind == DateTimeKind.Utc ? value : DateTime.SpecifyKind(value, DateTimeKind.Utc);
    }
}
