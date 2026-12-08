using AutoBooks.Data;
using AutoBooks.Models;
using AutoBooks.ViewModels.Admin;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Bson;
using MongoDB.Driver;

namespace AutoBooks.Controllers.Admin
{
    public class ReportsController : AdminControllerBase
    {
        public ReportsController(MongoDBContext db) : base(db)
        {
        }

        [HttpGet]
        public async Task<IActionResult> Index(string? status, string? severity)
        {
            var model = new ErrorReportListViewModel
            {
                StatusFilter = status ?? string.Empty,
                SeverityFilter = severity ?? string.Empty
            };

            var reports = await Db.ErrorReports
                .Find(_ => true)
                .SortByDescending(r => r.CreatedAt)
                .ToListAsync();

            if (!string.IsNullOrEmpty(model.StatusFilter))
            {
                reports = reports
                    .Where(r => string.Equals(r.Status, model.StatusFilter, StringComparison.OrdinalIgnoreCase))
                    .ToList();
            }

            if (!string.IsNullOrEmpty(model.SeverityFilter))
            {
                reports = reports
                    .Where(r => string.Equals(r.Severity, model.SeverityFilter, StringComparison.OrdinalIgnoreCase))
                    .ToList();
            }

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
                ResolvedAt = r.ResolvedAt
            }).ToList();

            return View(model);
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

            return View(new ErrorReportDetailsViewModel
            {
                Id = report.Id,
                Title = report.Title,
                Description = report.Description,
                Severity = report.Severity,
                Status = report.Status,
                ReporterName = report.ReporterName,
                CreatedAt = report.CreatedAt,
                ResolvedAt = report.ResolvedAt,
                ResolutionNotes = report.ResolutionNotes
            });
        }

        [HttpGet]
        public IActionResult Create()
        {
            return View(new ErrorReportCreateViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(ErrorReportCreateViewModel model)
        {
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
        public async Task<IActionResult> Resolve(string id, string? notes)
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

            await Db.ErrorReports.UpdateOneAsync(r => r.Id == report.Id, Builders<ErrorReports>.Update
                .Set(r => r.Status, "resolved")
                .Set(r => r.ResolvedAt, DateTime.UtcNow)
                .Set(r => r.ResolutionNotes, string.IsNullOrWhiteSpace(notes) ? null : notes.Trim()));

            TempData["ReportsMessage"] = "The report was marked resolved.";

            return RedirectToAction(nameof(Index));
        }

        // About 100 characters for the list, trimmed with "...".
        private static string PreviewText(string? text)
        {
            var value = (text ?? string.Empty).Trim();

            return value.Length <= 100 ? value : value[..100].TrimEnd() + "...";
        }
    }
}
