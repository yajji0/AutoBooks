using AutoBooks.Data;
using AutoBooks.Models;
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
        [Authorize(Roles = "admin")]
        public async Task<IActionResult> Index()
        {
            var policy = await Db.Settings.Find(s => s.Id == "library_policy").FirstOrDefaultAsync();

            if (policy is null)
            {
                return View(new SettingsViewModel());
            }

            return View(new SettingsViewModel
            {
                LoanPeriodDays = policy.LoanPeriodDays,
                MaxRenewals = policy.MaxRenewals,
                ReservationHoldHours = policy.ReservationHoldHours,
                OverdueGraceDays = policy.OverdueGraceDays,
                MaxActiveLoans = policy.MaxActiveLoans,
                InactivityDeactivationDays = policy.InactivityDeactivationDays,
                FinePerDayPhp = policy.FinePerDayPhp,
                Currency = policy.Currency
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "admin")]
        public async Task<IActionResult> Index(SettingsViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            await Db.Settings.ReplaceOneAsync(s => s.Id == "library_policy", new LibrarySettings
            {
                Id = "library_policy",
                LoanPeriodDays = model.LoanPeriodDays,
                MaxRenewals = model.MaxRenewals,
                ReservationHoldHours = model.ReservationHoldHours,
                OverdueGraceDays = model.OverdueGraceDays,
                MaxActiveLoans = model.MaxActiveLoans,
                InactivityDeactivationDays = model.InactivityDeactivationDays,
                FinePerDayPhp = model.FinePerDayPhp,
                Currency = string.IsNullOrWhiteSpace(model.Currency) ? "PHP" : model.Currency.Trim(),
                UpdatedAt = DateTime.UtcNow
            }, new ReplaceOptions { IsUpsert = true });

            TempData["SettingsMessage"] = "Library policy saved.";

            return RedirectToAction(nameof(Index));
        }
    }
}
