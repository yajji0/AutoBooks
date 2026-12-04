using AutoBooks.Data;
using AutoBooks.Models;
using AutoBooks.ViewModels.Admin;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Bson;
using MongoDB.Driver;
using System.Security.Claims;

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

            var reporterIds = reports
                .Where(r => r.ReporterUserId is not null)
                .Select(r => r.ReporterUserId!.Value)
                .Distinct()
                .ToList();

            var reporters = await Db.Users.Find(Builders<ApplicationUser>.Filter.In(u => u.Id, reporterIds)).ToListAsync();
            var reporterLookup = reporters.ToDictionary(u => u.Id);

            model.Reports = reports.Select(r => new ErrorReportRowViewModel
            {
                Id = r.Id,
                Title = r.Title,
                Severity = r.Severity,
                Status = r.Status,
                ReporterName = r.ReporterUserId is null
                    ? string.Empty
                    : reporterLookup.GetValueOrDefault(r.ReporterUserId.Value)?.FullName ?? string.Empty,
                CreatedAt = r.CreatedAt,
                ResolvedAt = r.ResolvedAt
            }).ToList();

            return View(model);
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

            ObjectId? reporterId = ObjectId.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

            await Db.ErrorReports.InsertOneAsync(new ErrorReports
            {
                ReporterUserId = reporterId,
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
    }
}
