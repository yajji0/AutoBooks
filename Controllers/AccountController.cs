using AutoBooks.Data;
using AutoBooks.Models;
using AutoBooks.Services;
using AutoBooks.ViewModels.Account;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Driver;
using System.Security.Claims;

namespace AutoBooks.Controllers
{
    public class AccountController : Controller
    {
        private static readonly PasswordHasher<StaffUser> Hasher = new();

        private readonly MongoDBContext _db;

        public AccountController(MongoDBContext db)
        {
            _db = db;
        }

        [HttpGet]
        public IActionResult Login(string? returnUrl)
        {
            if (User.Identity?.IsAuthenticated == true)
            {
                return RedirectToAction("Index", "Overview");
            }

            return View(new LoginViewModel { ReturnUrl = returnUrl });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel model)
        {
            var viewModel = new LoginViewModel
            {
                Email = model.Email,
                RememberMe = model.RememberMe,
                ReturnUrl = model.ReturnUrl
            };

            if (!ModelState.IsValid)
            {
                return View(viewModel);
            }

            var email = model.Email!.Trim().ToLowerInvariant();
            var staff = await _db.Users.Find(u => u.Email == email).FirstOrDefaultAsync();

            if (staff is null || !PasswordMatches(staff, model.Password!))
            {
                ModelState.AddModelError(string.Empty, "Email or password is incorrect.");
                return View(viewModel);
            }

            if (!StaffRoles.All.Contains(staff.Role) ||
                !string.Equals(staff.Status, "active", StringComparison.OrdinalIgnoreCase))
            {
                ModelState.AddModelError(string.Empty, "This account cannot sign in to the librarian workspace.");
                return View(viewModel);
            }

            var claims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier, staff.Id.ToString()),
                new(ClaimTypes.Name, staff.FullName),
                new(ClaimTypes.Email, staff.Email),
                new(ClaimTypes.Role, staff.Role)
            };

            await HttpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme)),
                new AuthenticationProperties { IsPersistent = model.RememberMe });

            await Audit.WriteAsync(
                _db,
                staff.FullName,
                "login",
                "user",
                staff.Id,
                "Signed in",
                HttpContext.Connection.RemoteIpAddress?.ToString());

            if (!string.IsNullOrEmpty(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
            {
                return LocalRedirect(model.ReturnUrl);
            }

            return RedirectToAction("Index", "Overview");
        }

        private static bool PasswordMatches(StaffUser staff, string password)
        {
            if (string.IsNullOrEmpty(staff.PasswordHash))
            {
                return false;
            }

            try
            {
                return Hasher.VerifyHashedPassword(staff, staff.PasswordHash, password)
                    != PasswordVerificationResult.Failed;
            }
            catch (FormatException)
            {
                return false;
            }
        }

        [Authorize(Roles = StaffRoles.Staff)]
        [HttpGet]
        public IActionResult ChangePassword()
        {
            return View(new ChangePasswordViewModel());
        }

        [Authorize(Roles = StaffRoles.Staff)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var id = User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (!MongoDB.Bson.ObjectId.TryParse(id, out var staffId))
            {
                return RedirectToAction(nameof(Login));
            }

            var staff = await _db.Users.Find(u => u.Id == staffId).FirstOrDefaultAsync();

            if (staff is null)
            {
                return RedirectToAction(nameof(Login));
            }

            if (!PasswordMatches(staff, model.CurrentPassword!))
            {
                ModelState.AddModelError(nameof(model.CurrentPassword), "Your current password is incorrect.");
                return View(model);
            }

            staff.PasswordHash = Hasher.HashPassword(staff, model.NewPassword!);
            await _db.Users.UpdateOneAsync(
                u => u.Id == staff.Id,
                Builders<StaffUser>.Update
                    .Set(u => u.PasswordHash, staff.PasswordHash)
                    .Set(u => u.UpdatedAt, DateTime.UtcNow));

            await Audit.WriteAsync(
                _db,
                staff.FullName,
                "change-password",
                "user",
                staff.Id,
                "Changed own password",
                HttpContext.Connection.RemoteIpAddress?.ToString());

            TempData["PasswordMessage"] = "Your password was changed. Use it the next time you sign in.";

            return RedirectToAction(nameof(ChangePassword));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);

            return RedirectToAction(nameof(Login));
        }
    }
}
