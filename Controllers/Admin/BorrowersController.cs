using AutoBooks.Data;
using AutoBooks.Models;
using AutoBooks.Services;
using AutoBooks.ViewModels.Borrowers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using MongoDB.Bson;
using MongoDB.Driver;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using System.Text.RegularExpressions;
using static AutoBooks.Services.UtcDate;

namespace AutoBooks.Controllers.Admin
{
    public class BorrowersController : AdminControllerBase
    {
        private readonly FormTokenService _tokens;
        private readonly ILogger<BorrowersController> _logger;

        public BorrowersController(MongoDBContext db, FormTokenService tokens, ILogger<BorrowersController> logger) : base(db)
        {
            _tokens = tokens;
            _logger = logger;
        }

        private async Task<List<string>> CourseOptionsAsync()
        {
            var existing = await Db.Borrowers.DistinctAsync(b => b.Course, Builders<Borrower>.Filter.Ne(b => b.Course, string.Empty));
            var list = Courses.Starter.ToList();
            foreach (var c in await existing.ToListAsync())
                if (!string.IsNullOrWhiteSpace(c) && !list.Contains(c, StringComparer.OrdinalIgnoreCase)) list.Add(c.Trim());
            return list;
        }

        private static string? ResolveBlockReason(string? reason, string? otherText, ModelStateDictionary modelState)
        {
            if (string.IsNullOrWhiteSpace(reason)) return null;
            if (reason == BlockReasons.Other)
            {
                var t = (otherText ?? string.Empty).Trim();
                if (t.Length < 5)
                {
                    modelState.AddModelError("BlockReason", "Tell us why this borrower is blocked (at least 5 characters).");
                    return null;
                }
                return t;
            }
            return reason.Trim();
        }

        [HttpGet]
        [EnableRateLimiting("staff-search")]
        public async Task<IActionResult> Index(string? search, string? show, int page = 1)
        {
            var model = new BorrowerListViewModel
            {
                Search = SearchLimits.Cap(search),
                Show = ArchiveView.Normalize(show),
                Page = SearchLimits.CapPage(page)
            };

            var filter = Builders<Borrower>.Filter.Empty;
            if (model.Show == ArchiveView.Active)
                filter &= Builders<Borrower>.Filter.Ne(b => b.IsArchived, true);
            else if (model.Show == ArchiveView.Archived)
                filter &= Builders<Borrower>.Filter.Eq(b => b.IsArchived, true);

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
                    BlockedReason = b.BlockedReason,
                    IsArchived = b.IsArchived,
                    ArchiveReason = b.ArchiveReason,
                    ActiveLoans = loans.Count,
                    OverdueLoans = loans.Count(l => AsUtc(l.DueAt) < now)
                };
            }).ToList();

            foreach (var borrower in model.Borrowers)
                borrower.FormToken = await _tokens.IssueAsync();

            ViewData["FormToken"] = await _tokens.IssueAsync();
            return await PartialHelper.PartialOrView(this, "_BorrowersResults", model);
        }

        [HttpGet]
        public async Task<IActionResult> Create()
        {
            return View(new BorrowerFormViewModel { FormToken = await _tokens.IssueAsync(), CourseOptions = await CourseOptionsAsync() });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(BorrowerFormViewModel model)
        {
            if (!await _tokens.TryConsumeAsync(model.FormToken))
            {
                TempData["BorrowerMessage"] = "This was already done.";
                return RedirectToAction(nameof(Index));
            }
            model.FormToken = await _tokens.IssueAsync();
            model.CourseOptions = await CourseOptionsAsync();

            model.FullName = (model.FullName ?? string.Empty).Trim();
            model.Course = (model.Course ?? string.Empty).Trim();
            model.Contact = (model.Contact ?? string.Empty).Trim();
            model.StudentId = StudentId.Clean(model.StudentId);

            model.FullName = BookFormValidator.Collapse(model.FullName);
            model.Course = BookFormValidator.Collapse(model.Course);
            model.Contact = ContactNumber.Clean(model.Contact);
            if (!PersonName.IsValid(model.FullName))
            {
                ModelState.AddModelError(nameof(model.FullName), PersonName.Message);
            }
            if (!StudentId.IsValid(model.StudentId))
            {
                ModelState.AddModelError(nameof(model.StudentId), StudentId.ErrorMessage);
            }
            if (!ContactNumber.IsValid(model.Contact))
            {
                ModelState.AddModelError(nameof(model.Contact), ContactNumber.ErrorMessage);
            }
            if (model.Course.Length > 100) ModelState.AddModelError(nameof(model.Course), "Course must be at most 100 characters.");

            if (string.IsNullOrWhiteSpace(model.StudentId))
            {
                ModelState.AddModelError(nameof(model.StudentId), "A student ID is required.");
                return View(model);
            }

            var existing = await BorrowerIdentity.FindAsync(Db, model.StudentId);

            if (existing is not null && existing.IsArchived)
            {
                ShowExisting(model, existing);
                ModelState.AddModelError(nameof(model.StudentId), "This student ID belongs to an archived borrower. Restore it from the Borrowers list (Show: Archived).");
                return View(model);
            }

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
                FormToken = await _tokens.IssueAsync(),
                CourseOptions = await CourseOptionsAsync(),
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
            if (!await _tokens.TryConsumeAsync(model.FormToken))
            {
                TempData["BorrowerMessage"] = "This was already done.";
                return RedirectToAction(nameof(Index));
            }
            model.FormToken = await _tokens.IssueAsync();
            model.CourseOptions = await CourseOptionsAsync();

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
            model.StudentId = StudentId.Clean(model.StudentId);

            // Trim and collapse spaces; reject symbol-only names and bad contact.
            model.FullName = BookFormValidator.Collapse(model.FullName);
            model.Course = BookFormValidator.Collapse(model.Course);
            model.Contact = ContactNumber.Clean(model.Contact);
            if (!PersonName.IsValid(model.FullName))
            {
                ModelState.AddModelError(nameof(model.FullName), PersonName.Message);
            }
            if (!StudentId.IsValid(model.StudentId))
            {
                ModelState.AddModelError(nameof(model.StudentId), StudentId.ErrorMessage);
            }
            if (!ContactNumber.IsValid(model.Contact))
            {
                ModelState.AddModelError(nameof(model.Contact), ContactNumber.ErrorMessage);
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
                .Set(b => b.Contact, ContactNumber.Clean(model.Contact))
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
                FormToken = await _tokens.IssueAsync(),
                BlockedReason = borrower.BlockedReason,
                IsArchived = borrower.IsArchived,
                ArchiveReason = borrower.ArchiveReason,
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

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SetStatus(string id, string status, string? formToken, string? blockReason, string? blockReasonOther)
        {
            if (!await _tokens.TryConsumeAsync(formToken))
            {
                TempData["BorrowerMessage"] = "This was already done.";
                return RedirectToAction(nameof(Index));
            }
            if (!ObjectId.TryParse(id, out var borrowerId) || (status != "Active" && status != "blocked"))
            {
                return BadRequest();
            }
            var borrower = await Db.Borrowers.Find(b => b.Id == borrowerId).FirstOrDefaultAsync();
            if (borrower is null) return NotFound();

            string? reason = null;
            if (status == "blocked")
            {
                reason = ResolveBlockReason(blockReason, blockReasonOther, ModelState);
                if (!ModelState.IsValid)
                {
                    TempData["BorrowerError"] = ModelState.Values.SelectMany(v => v.Errors).FirstOrDefault()?.ErrorMessage;
                    return RedirectToAction(nameof(Index));
                }
            }

            var update = status == "blocked"
                ? Builders<Borrower>.Update.Set(b => b.Status, BorrowerStatus.Blocked).Set(b => b.BlockedReason, reason)
                : Builders<Borrower>.Update.Set(b => b.Status, BorrowerStatus.Active).Set(b => b.BlockedReason, (string?)null);
            await Db.Borrowers.UpdateOneAsync(b => b.Id == borrowerId, update);

            await WriteAuditAsync(
                status == "blocked" ? AuditActions.Block : AuditActions.Unblock,
                AuditEntities.Borrower,
                borrowerId,
                status == "blocked"
                    ? $"{borrower.FullName} ({borrower.StudentId}) blocked" + (string.IsNullOrWhiteSpace(reason) ? string.Empty : $" \u2014 {reason}")
                    : $"{borrower.FullName} ({borrower.StudentId}) unblocked");

            TempData["BorrowerMessage"] = status == "blocked" ? "Borrower blocked." : "Borrower unblocked.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = StaffRoles.Admin)]
        public async Task<IActionResult> Archive(string id, string? formToken, string? archiveReason, string? returnUrl)
        {
            if (!await _tokens.TryConsumeAsync(formToken))
            {
                TempData["BorrowerMessage"] = "This was already done.";
                return RedirectToAction(nameof(Index));
            }
            if (!ObjectId.TryParse(id, out var borrowerId)) return NotFound();
            var borrower = await Db.Borrowers.Find(b => b.Id == borrowerId).FirstOrDefaultAsync();
            if (borrower is null) return NotFound();

            var reason = string.IsNullOrWhiteSpace(archiveReason) ? null : archiveReason.Trim();
            await Db.Borrowers.UpdateOneAsync(b => b.Id == borrowerId, Builders<Borrower>.Update
                .Set(b => b.IsArchived, true).Set(b => b.ArchivedAt, DateTime.UtcNow)
                .Set(b => b.ArchivedBy, StaffName).Set(b => b.ArchiveReason, reason));

            await WriteAuditAsync(AuditActions.Archive, AuditEntities.Borrower, borrowerId,
                $"Borrower archived: {borrower.FullName} ({borrower.StudentId})" + (reason is null ? string.Empty : $" (reason: {reason})"));

            TempData["BorrowerMessage"] = "Borrower archived.";
            return !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl) ? LocalRedirect(returnUrl) : RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = StaffRoles.Admin)]
        public async Task<IActionResult> Restore(string id, string? formToken, string? returnUrl)
        {
            if (!await _tokens.TryConsumeAsync(formToken))
            {
                TempData["BorrowerMessage"] = "This was already done.";
                return RedirectToAction(nameof(Index));
            }
            if (!ObjectId.TryParse(id, out var borrowerId)) return NotFound();
            var borrower = await Db.Borrowers.Find(b => b.Id == borrowerId).FirstOrDefaultAsync();
            if (borrower is null) return NotFound();

            // Archived merged records had their StudentId cleared; leave as-is.
            await Db.Borrowers.UpdateOneAsync(b => b.Id == borrowerId, Builders<Borrower>.Update
                .Set(b => b.IsArchived, false).Set(b => b.ArchivedAt, (DateTime?)null)
                .Set(b => b.ArchivedBy, (string?)null).Set(b => b.ArchiveReason, (string?)null));

            await WriteAuditAsync(AuditActions.Restore, AuditEntities.Borrower, borrowerId,
                $"Borrower restored: {borrower.FullName} ({borrower.StudentId})");

            TempData["BorrowerMessage"] = "Borrower restored.";
            return !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl) ? LocalRedirect(returnUrl) : RedirectToAction(nameof(Index));
        }
    }
}
