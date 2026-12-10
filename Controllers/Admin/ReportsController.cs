using AutoBooks.Data;
using AutoBooks.Models;
using AutoBooks.Services;
using AutoBooks.ViewModels.Admin;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using MongoDB.Bson;
using MongoDB.Driver;
using System.Text.RegularExpressions;

namespace AutoBooks.Controllers.Admin
{
    public class ReportsController : AdminControllerBase
    {
        private readonly FormTokenService _tokens;

        public ReportsController(MongoDBContext db, FormTokenService tokens) : base(db)
        {
            _tokens = tokens;
        }

        [HttpGet]
        [EnableRateLimiting("staff-search")]
        public async Task<IActionResult> Index(string? status, string? severity, string? show, int page = 1)
        {
            var model = new ErrorReportListViewModel
            {
                StatusFilter = status ?? string.Empty,
                SeverityFilter = severity ?? string.Empty,
                Show = ArchiveView.Normalize(show),
                Page = SearchLimits.CapPage(page)
            };

            var filters = new List<FilterDefinition<ErrorReports>>();
            if (model.Show == ArchiveView.Active)
                filters.Add(Builders<ErrorReports>.Filter.Ne(r => r.IsArchived, true));
            else if (model.Show == ArchiveView.Archived)
                filters.Add(Builders<ErrorReports>.Filter.Eq(r => r.IsArchived, true));

            if (!string.IsNullOrEmpty(model.StatusFilter))
            {
                filters.Add(Builders<ErrorReports>.Filter.Regex(
                    r => r.Status,
                    new BsonRegularExpression($"^{Regex.Escape(model.StatusFilter)}$", "i")));
            }

            if (!string.IsNullOrEmpty(model.SeverityFilter))
            {
                filters.Add(Builders<ErrorReports>.Filter.Regex(
                    r => r.Severity,
                    new BsonRegularExpression($"^{Regex.Escape(model.SeverityFilter)}$", "i")));
            }

            var filter = filters.Count == 0
                ? Builders<ErrorReports>.Filter.Empty
                : Builders<ErrorReports>.Filter.And(filters);

            model.TotalCount = (int)await Db.ErrorReports.CountDocumentsAsync(filter);

            if (model.TotalPages > 0 && model.Page > model.TotalPages)
            {
                model.Page = model.TotalPages;
            }

            var reports = await Db.ErrorReports
                .Find(filter)
                .SortByDescending(r => r.CreatedAt)
                .Skip((model.Page - 1) * model.PageSize)
                .Limit(model.PageSize)
                .ToListAsync();

            model.Reports = reports.Select(r => new ErrorReportRowViewModel
            {
                Id = r.Id,
                Title = r.Title,
                Description = r.Description,
                DescriptionPreview = PreviewText(r.Description),
                Severity = r.Severity,
                Status = r.Status,
                ReporterName = r.ReporterName,
                CreatedAt = r.CreatedAt,
                ResolvedAt = r.ResolvedAt,
                ResolvedBy = r.ResolvedBy,
                IsArchived = r.IsArchived,
                ArchiveReason = r.ArchiveReason
            }).ToList();

            foreach (var report in model.Reports)
                report.RowFormToken = await _tokens.IssueAsync();

            ViewData["FormToken"] = await _tokens.IssueAsync();
            return await PartialHelper.PartialOrView(this, "_ReportsResults", model);
        }

        [HttpGet]
        public async Task<IActionResult> Details(string id)
        {
            if (!ObjectId.TryParse(id, out var reportId))
            {
                return NotFound();
            }

            var report = await Db.ErrorReports.Find(r => r.Id == reportId).FirstOrDefaultAsync();

            if (report is null)
            {
                return NotFound();
            }

            ViewData["FormToken"] = await _tokens.IssueAsync();
            return View(new ErrorReportDetailsViewModel
            {
                FormToken = await _tokens.IssueAsync(),
                Id = report.Id,
                Title = report.Title,
                Description = report.Description,
                Severity = report.Severity,
                Status = report.Status,
                ReporterName = report.ReporterName,
                CreatedAt = report.CreatedAt,
                ResolvedAt = report.ResolvedAt,
                ResolvedBy = report.ResolvedBy,
                ResolutionNotes = report.ResolutionNotes,
                IsArchived = report.IsArchived,
                ArchiveReason = report.ArchiveReason
            });
        }

        [HttpGet]
        public async Task<IActionResult> Create()
        {
            return View(new ErrorReportCreateViewModel { FormToken = await _tokens.IssueAsync() });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(ErrorReportCreateViewModel model)
        {
            if (!await _tokens.TryConsumeAsync(model.FormToken))
            {
                TempData["ReportsMessage"] = "This was already done.";
                return RedirectToAction(nameof(Index));
            }
            model.FormToken = await _tokens.IssueAsync();

            model.Title = BookFormValidator.Collapse(model.Title);
            model.Description = (model.Description ?? string.Empty).Trim();
            if (model.Title.Length < 3 || model.Title.Length > 120 || !model.Title.Any(char.IsLetterOrDigit))
                ModelState.AddModelError(nameof(model.Title), "Title must be 3 to 120 characters with a letter or digit.");
            if (model.Description.Length < 10 || model.Description.Length > 2000)
                ModelState.AddModelError(nameof(model.Description), "Description must be 10 to 2000 characters.");
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            await Db.ErrorReports.InsertOneAsync(new ErrorReports
            {
                ReporterName = StaffName,
                Title = model.Title.Trim(),
                Description = model.Description.Trim(),
                Severity = model.Severity,
                Status = "open",
                CreatedAt = DateTime.UtcNow
            });

            TempData["ReportsMessage"] = "The report was submitted.";

            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Resolve(string id, string? notes, string? returnUrl, string? formToken)
        {
            if (!await _tokens.TryConsumeAsync(formToken))
            {
                TempData["ReportsMessage"] = "This was already done.";
                return RedirectToAction(nameof(Index));
            }

            if (!ObjectId.TryParse(id, out var reportId))
            {
                return NotFound();
            }

            var report = await Db.ErrorReports.Find(r => r.Id == reportId).FirstOrDefaultAsync();

            if (report is null)
            {
                return NotFound();
            }

            await Db.ErrorReports.UpdateOneAsync(r => r.Id == report.Id, Builders<ErrorReports>.Update
                .Set(r => r.Status, "resolved")
                .Set(r => r.ResolvedAt, DateTime.UtcNow)
                .Set(r => r.ResolvedBy, StaffName)
                .Set(r => r.ResolutionNotes, string.IsNullOrWhiteSpace(notes) ? null : notes.Trim()));

            await WriteAuditAsync(
                AuditActions.ReportResolved,
                AuditEntities.ErrorReport,
                report.Id,
                report.Title);

            TempData["ReportsMessage"] = "Report resolved.";
            TempData["UndoReportId"] = report.Id.ToString();

            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            {
                return LocalRedirect(returnUrl);
            }

            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Reopen(string id, string? returnUrl, string? formToken)
        {
            if (!await _tokens.TryConsumeAsync(formToken))
            {
                TempData["ReportsMessage"] = "This was already done.";
                return RedirectToAction(nameof(Index));
            }

            if (!ObjectId.TryParse(id, out var reportId))
            {
                return NotFound();
            }

            var report = await Db.ErrorReports.Find(r => r.Id == reportId).FirstOrDefaultAsync();

            if (report is null)
            {
                return NotFound();
            }

            var oldNotes = report.ResolutionNotes;

            await Db.ErrorReports.UpdateOneAsync(r => r.Id == report.Id, Builders<ErrorReports>.Update
                .Set(r => r.Status, "open")
                .Set(r => r.ResolvedAt, (DateTime?)null)
                .Set(r => r.ResolvedBy, (string?)null)
                .Set(r => r.ResolutionNotes, (string?)null));

            var details = string.IsNullOrWhiteSpace(oldNotes)
                ? report.Title
                : $"{report.Title} (previous resolution notes: {oldNotes})";

            await WriteAuditAsync(
                AuditActions.ReportReopened,
                AuditEntities.ErrorReport,
                report.Id,
                details);

            TempData["ReportsMessage"] = "Report reopened.";

            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            {
                return LocalRedirect(returnUrl);
            }

            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = StaffRoles.Admin)]
        public async Task<IActionResult> Archive(string id, string? returnUrl, string? formToken, string? archiveReason)
        {
            if (!await _tokens.TryConsumeAsync(formToken))
            {
                TempData["ReportsMessage"] = "This was already done.";
                return RedirectToAction(nameof(Index));
            }

            if (!ObjectId.TryParse(id, out var reportId))
            {
                return NotFound();
            }

            var report = await Db.ErrorReports.Find(r => r.Id == reportId).FirstOrDefaultAsync();

            if (report is null)
            {
                return NotFound();
            }

            var title = report.Title;
            var lastStatus = report.Status;
            var reason = string.IsNullOrWhiteSpace(archiveReason) ? null : archiveReason.Trim();

            await Db.ErrorReports.UpdateOneAsync(r => r.Id == report.Id, Builders<ErrorReports>.Update
                .Set(r => r.IsArchived, true)
                .Set(r => r.ArchivedAt, DateTime.UtcNow)
                .Set(r => r.ArchivedBy, StaffName)
                .Set(r => r.ArchiveReason, reason));

            await WriteAuditAsync(
                AuditActions.ReportArchived,
                AuditEntities.ErrorReport,
                report.Id,
                $"{title} (last status: {lastStatus})" + (reason is null ? string.Empty : $" (reason: {reason})"));

            TempData["ReportsMessage"] = "Report archived.";

            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            {
                return LocalRedirect(returnUrl);
            }

            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = StaffRoles.Admin)]
        public async Task<IActionResult> Restore(string id, string? returnUrl, string? formToken)
        {
            if (!await _tokens.TryConsumeAsync(formToken))
            {
                TempData["ReportsMessage"] = "This was already done.";
                return RedirectToAction(nameof(Index));
            }

            if (!ObjectId.TryParse(id, out var reportId))
            {
                return NotFound();
            }

            var report = await Db.ErrorReports.Find(r => r.Id == reportId).FirstOrDefaultAsync();

            if (report is null)
            {
                return NotFound();
            }

            await Db.ErrorReports.UpdateOneAsync(r => r.Id == report.Id, Builders<ErrorReports>.Update
                .Set(r => r.IsArchived, false)
                .Set(r => r.ArchivedAt, (DateTime?)null)
                .Set(r => r.ArchivedBy, (string?)null)
                .Set(r => r.ArchiveReason, (string?)null));

            await WriteAuditAsync(
                AuditActions.ReportRestored,
                AuditEntities.ErrorReport,
                report.Id,
                report.Title);

            TempData["ReportsMessage"] = "Report restored.";

            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            {
                return LocalRedirect(returnUrl);
            }

            return RedirectToAction(nameof(Index));
        }

        private static string PreviewText(string? text)
        {
            var value = (text ?? string.Empty).Trim();

            return value.Length <= 100 ? value : value[..100].TrimEnd() + "...";
        }
    }
}
