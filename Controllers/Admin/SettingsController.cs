using AutoBooks.Data;
using AutoBooks.Models;
using AutoBooks.Services;
using AutoBooks.ViewModels.Admin;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Driver;

namespace AutoBooks.Controllers.Admin
{
    public class SettingsController : AdminControllerBase
    {
        public SettingsController(MongoDBContext db) : base(db)
        {
        }

        [HttpGet]
        [Authorize(Roles = StaffRoles.Admin)]
        public async Task<IActionResult> Index()
        {
            // A fresh database has no settings row. Use the policy defaults so the
            // form never shows, or saves, zeros.
            var policy = await Db.Settings.Find(s => s.Id == "library_policy").FirstOrDefaultAsync()
                ?? await LibraryPolicy.GetAsync(Db);

            return View(new SettingsViewModel
            {
                LibraryName = policy.LibraryName,
                Address = policy.Address,
                ContactEmail = policy.ContactEmail,
                ContactPhone = policy.ContactPhone,
                LoanPeriodDays = policy.LoanPeriodDays,
                OverdueGraceDays = policy.OverdueGraceDays,
                MaxActiveLoans = policy.MaxActiveLoans,
                FinePerDayPhp = policy.FinePerDayPhp,
                Currency = policy.Currency
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = StaffRoles.Admin)]
        public async Task<IActionResult> Index(SettingsViewModel model)
        {
            if (model.LoanPeriodDays < 1)
            {
                ModelState.AddModelError(string.Empty, "The borrowing period needs at least 1 day.");
            }

            if (model.MaxActiveLoans < 1)
            {
                ModelState.AddModelError(string.Empty, "Each borrower needs at least 1 book.");
            }

            if (model.OverdueGraceDays < 0)
            {
                ModelState.AddModelError(string.Empty, "Grace days cannot be negative.");
            }

            if (model.FinePerDayPhp < 0)
            {
                ModelState.AddModelError(string.Empty, "The fine cannot be negative.");
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var update = Builders<LibrarySettings>.Update
                .Set(s => s.LibraryName, model.LibraryName.Trim())
                .Set(s => s.Address, model.Address.Trim())
                .Set(s => s.ContactEmail, model.ContactEmail.Trim())
                .Set(s => s.ContactPhone, model.ContactPhone.Trim())
                .Set(s => s.LoanPeriodDays, model.LoanPeriodDays)
                .Set(s => s.OverdueGraceDays, model.OverdueGraceDays)
                .Set(s => s.MaxActiveLoans, model.MaxActiveLoans)
                .Set(s => s.FinePerDayPhp, model.FinePerDayPhp)
                .Set(s => s.Currency, string.IsNullOrWhiteSpace(model.Currency) ? "PHP" : model.Currency.Trim())
                .Set(s => s.UpdatedAt, DateTime.UtcNow);

            await Db.Settings.UpdateOneAsync(
                s => s.Id == "library_policy",
                update,
                new UpdateOptions { IsUpsert = true });

            await WriteAuditAsync(
                AuditActions.Update,
                AuditEntities.Settings,
                null,
                "Library settings saved");

            TempData["SettingsMessage"] = "Library settings saved.";

            return RedirectToAction(nameof(Index));
        }
    }
}
