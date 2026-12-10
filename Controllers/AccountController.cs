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

        // Cookie claim that tells the app the staff member must pick a new password first.
        private const string MustChangePasswordClaim = "must_change_password";

        // Cookie claim that ties the cookie to the current password. A reset changes it.
        private const string SessionStampClaim = "session_stamp";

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
                return User.HasClaim(MustChangePasswordClaim, "true")
                    ? RedirectToAction(nameof(ChangePassword))
                    : RedirectToAction("Index", "Overview");
            }

            return View(new LoginViewModel { ReturnUrl = returnUrl });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel model)
        {
            // A copy often adds a space or a newline. Trim the ends, never the inside.
            model.Email = (model.Email ?? string.Empty).Trim();
            model.Password = (model.Password ?? string.Empty).Trim();

            ModelState.Clear();
            TryValidateModel(model);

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

            var email = model.Email.ToLowerInvariant();

            if (LoginThrottle.IsBlocked(email))
            {
                ModelState.AddModelError(string.Empty, "Too many failed attempts. Try again in 15 minutes.");
                return View(viewModel);
            }

            var staff = await _db.Users.Find(u => u.Email == email).FirstOrDefaultAsync();

            if (staff is null || !PasswordMatches(staff, model.Password))
            {
                LoginThrottle.Fail(email);

                await Audit.WriteAsync(
                    _db,
                    email,
                    AuditActions.LoginFailed,
                    AuditEntities.User,
                    staff?.Id,
                    "Failed sign-in",
                    HttpContext.Connection.RemoteIpAddress?.ToString());

                ModelState.AddModelError(string.Empty, "Email or password is incorrect.");
                return View(viewModel);
            }

            LoginThrottle.Reset(email);

            if (!string.Equals(staff.Status, "Active", StringComparison.OrdinalIgnoreCase))
            {
                ModelState.AddModelError(string.Empty, "This account is blocked. Please contact an administrator.");
                return View(viewModel);
            }

            if (staff.IsArchived)
            {
                ModelState.AddModelError(string.Empty, "This account is archived. Please contact an administrator.");
                return View(viewModel);
            }

            if (!StaffRoles.All.Contains(staff.Role))
            {
                ModelState.AddModelError(string.Empty, "This account cannot sign in to the librarian workspace.");
                return View(viewModel);
            }

            await SignInStaffAsync(staff, model.RememberMe);

            await _db.Users.UpdateOneAsync(
                u => u.Id == staff.Id,
                Builders<StaffUser>.Update.Set(u => u.LastLoginAt, DateTime.UtcNow));

            await Audit.WriteAsync(
                _db,
                staff.FullName,
                AuditActions.Login,
                AuditEntities.User,
                staff.Id,
                "Signed in",
                HttpContext.Connection.RemoteIpAddress?.ToString());

            if (staff.MustChangePassword)
            {
                return RedirectToAction(nameof(ChangePassword));
            }

            if (!string.IsNullOrEmpty(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
            {
                return LocalRedirect(model.ReturnUrl);
            }

            return RedirectToAction("Index", "Overview");
        }

        [HttpGet]
        public IActionResult ForgotPassword()
        {
            if (User.Identity?.IsAuthenticated == true)
            {
                return RedirectToAction("Index", "Overview");
            }

            return View();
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
        public async Task<IActionResult> ChangePassword()
        {
            var staff = await CurrentStaffAsync();

            ViewData["MustChangePassword"] = staff?.MustChangePassword == true;

            return View(new ChangePasswordViewModel());
        }

        [Authorize(Roles = StaffRoles.Staff)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model)
        {
            var staff = await CurrentStaffAsync();

            if (staff is null)
            {
                return RedirectToAction(nameof(Login));
            }

            ViewData["MustChangePassword"] = staff.MustChangePassword;

            // Trim the ends of every password, then validate the trimmed values.
            model.CurrentPassword = (model.CurrentPassword ?? string.Empty).Trim();
            model.NewPassword = (model.NewPassword ?? string.Empty).Trim();
            model.ConfirmPassword = (model.ConfirmPassword ?? string.Empty).Trim();

            ModelState.Clear();
            TryValidateModel(model);

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            if (!PasswordMatches(staff, model.CurrentPassword))
            {
                ModelState.AddModelError(nameof(model.CurrentPassword), "Your current password is incorrect.");
                return View(model);
            }

            // The new password must be different from the one that is set now.
            if (PasswordMatches(staff, model.NewPassword))
            {
                ModelState.AddModelError(nameof(model.NewPassword), "Choose a password that is different from the current one.");
                return View(model);
            }

            staff.PasswordHash = Hasher.HashPassword(staff, model.NewPassword);
            staff.SessionStamp = Guid.NewGuid().ToString("N");

            await _db.Users.UpdateOneAsync(
                u => u.Id == staff.Id,
                Builders<StaffUser>.Update
                    .Set(u => u.PasswordHash, staff.PasswordHash)
                    .Set(u => u.MustChangePassword, false)
                    .Set(u => u.SessionStamp, staff.SessionStamp)
                    .Set(u => u.UpdatedAt, DateTime.UtcNow));

            staff.MustChangePassword = false;

            await Audit.WriteAsync(
                _db,
                staff.FullName,
                AuditActions.ChangePassword,
                AuditEntities.User,
                staff.Id,
                "Changed own password",
                HttpContext.Connection.RemoteIpAddress?.ToString());

            // Refresh the cookie so the must-change claim is gone.
            var auth = await HttpContext.AuthenticateAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            await SignInStaffAsync(staff, auth.Properties?.IsPersistent ?? false);

            TempData["PasswordMessage"] = "Your password was changed. Use it the next time you sign in.";

            return RedirectToAction("Index", "Overview");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);

            return RedirectToAction(nameof(Login));
        }

        private async Task<StaffUser?> CurrentStaffAsync()
        {
            var id = User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (!MongoDB.Bson.ObjectId.TryParse(id, out var staffId))
            {
                return null;
            }

            return await _db.Users.Find(u => u.Id == staffId).FirstOrDefaultAsync();
        }

        private async Task SignInStaffAsync(StaffUser staff, bool isPersistent)
        {
            var claims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier, staff.Id.ToString()),
                new(ClaimTypes.Name, staff.FullName),
                new(ClaimTypes.Email, staff.Email),
                new(ClaimTypes.Role, staff.Role)
            };

            if (staff.MustChangePassword)
            {
                claims.Add(new Claim(MustChangePasswordClaim, "true"));
            }

            if (!string.IsNullOrEmpty(staff.SessionStamp))
            {
                claims.Add(new Claim(SessionStampClaim, staff.SessionStamp));
            }

            await HttpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme)),
                new AuthenticationProperties { IsPersistent = isPersistent });
        }
    }
}
