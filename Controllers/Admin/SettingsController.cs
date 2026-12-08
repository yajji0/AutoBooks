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
            var policy = await Db.Settings.Find(s => s.Id == "library_policy").FirstOrDefaultAsync();

            if (policy is null)
            {
                return View(new SettingsViewModel());
            }

            return View(new SettingsViewModel
            {
                LibraryName = policy.LibraryName,
                Address = policy.Address,
                ContactEmail = policy.ContactEmail,
                ContactPhone = policy.ContactPhone,
                LoanPeriodDays = policy.LoanPeriodDays,
                MaxRenewals = policy.MaxRenewals,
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
                .Set(s => s.MaxRenewals, model.MaxRenewals)
                .Set(s => s.OverdueGraceDays, model.OverdueGraceDays)
                .Set(s => s.MaxActiveLoans, model.MaxActiveLoans)
                .Set(s => s.FinePerDayPhp, model.FinePerDayPhp)
                .Set(s => s.Currency, string.IsNullOrWhiteSpace(model.Currency) ? "PHP" : model.Currency.Trim())
                .Set(s => s.UpdatedAt, DateTime.UtcNow);

            await Db.Settings.UpdateOneAsync(
                s => s.Id == "library_policy",
                update,
                new UpdateOptions { IsUpsert = true });

            TempData["SettingsMessage"] = "Library settings saved.";

            return RedirectToAction(nameof(Index));
        }
    }
}
