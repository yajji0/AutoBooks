using AutoBooks.Data;
using AutoBooks.Models;
using AutoBooks.ViewModels.Account;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Bson;
using MongoDB.Driver;
using System.Security.Claims;

namespace AutoBooks.Controllers
{
    public class AccountController : Controller
    {
        private static readonly PasswordHasher<ApplicationUser> Hasher = new();

        private readonly MongoDBContext _db;

        public AccountController(MongoDBContext db)
        {
            _db = db;
        }

        public IActionResult Index()
        {
            return RedirectToAction(nameof(Profile));
        }

        [HttpGet]
        public IActionResult Login(string? returnUrl)
        {
            if (User.Identity?.IsAuthenticated == true)
            {
                return RedirectToAction(nameof(Profile));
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

            var user = await FindByEmailAsync(model.Email);

            if (user is null || string.IsNullOrEmpty(user.PasswordHash) ||
                Hasher.VerifyHashedPassword(user, user.PasswordHash, model.Password) == PasswordVerificationResult.Failed)
            {
                ModelState.AddModelError(string.Empty, "Email or password is incorrect.");
                return View(viewModel);
            }

            if (!string.Equals(user.Status, "active", StringComparison.OrdinalIgnoreCase))
            {
                ModelState.AddModelError(string.Empty, "This account is not active. Please ask a librarian for help.");
                return View(viewModel);
            }

            var now = DateTime.UtcNow;

            await _db.Users.UpdateOneAsync(u => u.Id == user.Id, Builders<ApplicationUser>.Update
                .Set(u => u.LastLoginAt, now)
                .Set(u => u.LastActiveAt, now));

            await SignInAsync(user, model.RememberMe);

            if (!string.IsNullOrEmpty(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
            {
                return LocalRedirect(model.ReturnUrl);
            }

            return RedirectToAction(nameof(Profile));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);

            return RedirectToAction("Index", "Discover");
        }

        [HttpGet]
        public async Task<IActionResult> Register()
        {
            if (User.Identity?.IsAuthenticated == true)
            {
                return RedirectToAction(nameof(Profile));
            }

            return View(new RegisterViewModel { Branches = await LoadBranchesAsync() });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(RegisterViewModel model)
        {
            if (!model.PasswordsMatch)
            {
                ModelState.AddModelError(nameof(model.ConfirmPassword), "Passwords do not match.");
            }

            if (!model.AcceptTerms)
            {
                ModelState.AddModelError(nameof(model.AcceptTerms), "Please accept the library terms.");
            }

            if (model.HomeBranchId == ObjectId.Empty)
            {
                ModelState.AddModelError(nameof(model.HomeBranchId), "Choose a home branch.");
            }

            if (await EmailExistsAsync(model.Email))
            {
                ModelState.AddModelError(nameof(model.Email), "An account with this email already exists.");
            }

            if (!ModelState.IsValid)
            {
                model.Branches = await LoadBranchesAsync();
                model.Password = string.Empty;
                model.ConfirmPassword = string.Empty;
                return View(model);
            }

            var now = DateTime.UtcNow;

            var user = new ApplicationUser
            {
                FullName = model.FullName.Trim(),
                Email = model.Email.Trim().ToLowerInvariant(),
                Role = "patron",
                Status = "active",
                PhoneNumber = model.PhoneNumber.Trim(),
                HomeBranchId = model.HomeBranchId,
                Address = new UserAddress
                {
                    Street = model.Street.Trim(),
                    District = model.District.Trim(),
                    City = model.City.Trim(),
                    Region = model.Region.Trim(),
                    PostalCode = model.PostalCode.Trim()
                },
                CreatedAt = now,
                UpdatedAt = now,
                LastActiveAt = now
            };

            user.PasswordHash = Hasher.HashPassword(user, model.Password);

            await _db.Users.InsertOneAsync(user);
            await SignInAsync(user, false);

            return RedirectToAction(nameof(Profile));
        }

        [Authorize]
        [HttpGet]
        public async Task<IActionResult> Profile()
        {
            var user = await CurrentUserAsync();

            if (user is null)
            {
                return Challenge();
            }

            return View(await BuildProfileAsync(user));
        }

        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Profile(ProfileViewModel model)
        {
            var user = await CurrentUserAsync();

            if (user is null)
            {
                return Challenge();
            }

            if (model.HomeBranchId == ObjectId.Empty)
            {
                ModelState.AddModelError(nameof(model.HomeBranchId), "Choose a home branch.");
            }

            if (!ModelState.IsValid)
            {
                var viewModel = await BuildProfileAsync(user);
                viewModel.FullName = model.FullName;
                viewModel.PhoneNumber = model.PhoneNumber;
                viewModel.Street = model.Street;
                viewModel.District = model.District;
                viewModel.City = model.City;
                viewModel.Region = model.Region;
                viewModel.PostalCode = model.PostalCode;
                viewModel.HomeBranchId = model.HomeBranchId;
                viewModel.HomeBranchName = viewModel.Branches
                    .FirstOrDefault(branch => branch.Id == model.HomeBranchId)?.Name ?? string.Empty;

                return View(viewModel);
            }

            await _db.Users.UpdateOneAsync(u => u.Id == user.Id, Builders<ApplicationUser>.Update
                .Set(u => u.FullName, model.FullName.Trim())
                .Set(u => u.PhoneNumber, model.PhoneNumber.Trim())
                .Set(u => u.Address.Street, model.Street.Trim())
                .Set(u => u.Address.District, model.District.Trim())
                .Set(u => u.Address.City, model.City.Trim())
                .Set(u => u.Address.Region, model.Region.Trim())
                .Set(u => u.Address.PostalCode, model.PostalCode.Trim())
                .Set(u => u.HomeBranchId, model.HomeBranchId)
                .Set(u => u.UpdatedAt, DateTime.UtcNow));

            TempData["ProfileSaved"] = "Your profile was saved.";

            return RedirectToAction(nameof(Profile));
        }

        private async Task<ApplicationUser?> CurrentUserAsync()
        {
            var id = User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (!ObjectId.TryParse(id, out var userId))
            {
                return null;
            }

            return await _db.Users.Find(u => u.Id == userId).FirstOrDefaultAsync();
        }

        private async Task<ApplicationUser?> FindByEmailAsync(string email)
        {
            var normalized = email.Trim().ToLowerInvariant();

            return await _db.Users.Find(u => u.Email == normalized).FirstOrDefaultAsync();
        }

        private async Task<bool> EmailExistsAsync(string email)
        {
            var normalized = email.Trim().ToLowerInvariant();

            return await _db.Users.CountDocumentsAsync(u => u.Email == normalized) > 0;
        }

        private async Task<List<BranchOptionViewModel>> LoadBranchesAsync()
        {
            var branches = await _db.Branches.Find(_ => true).SortBy(branch => branch.Name).ToListAsync();

            return branches.Select(branch => new BranchOptionViewModel
            {
                Id = branch.Id,
                Name = branch.Name,
                Code = branch.Code,
                City = branch.Address.City
            }).ToList();
        }

        private async Task<ProfileViewModel> BuildProfileAsync(ApplicationUser user)
        {
            var branches = await LoadBranchesAsync();

            return new ProfileViewModel
            {
                Id = user.Id,
                FullName = user.FullName,
                Email = user.Email,
                PhoneNumber = user.PhoneNumber,
                Role = user.Role,
                Status = user.Status,
                CreatedAt = user.CreatedAt,
                LastLoginAt = user.LastLoginAt == default ? null : user.LastLoginAt,
                Street = user.Address.Street,
                District = user.Address.District,
                City = user.Address.City,
                Region = user.Address.Region,
                PostalCode = user.Address.PostalCode,
                HomeBranchId = user.HomeBranchId,
                HomeBranchName = branches.FirstOrDefault(branch => branch.Id == user.HomeBranchId)?.Name ?? string.Empty,
                Branches = branches,
                ActiveLoans = user.Stats.ActiveLoans,
                OverdueLoans = user.Stats.OverdueLoans,
                CompletedLoans = user.Stats.CompletedLoans
            };
        }

        private async Task SignInAsync(ApplicationUser user, bool persistent)
        {
            var claims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new(ClaimTypes.Name, user.FullName),
                new(ClaimTypes.Email, user.Email),
                new(ClaimTypes.Role, string.IsNullOrEmpty(user.Role) ? "patron" : user.Role)
            };

            var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);

            await HttpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                new ClaimsPrincipal(identity),
                new AuthenticationProperties { IsPersistent = persistent });
        }
    }
}
