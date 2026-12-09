using AutoBooks.Data;
using AutoBooks.Models;
using AutoBooks.Services;
using AutoBooks.ViewModels.Admin;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Bson;
using MongoDB.Driver;
using System.Security.Claims;

namespace AutoBooks.Controllers.Admin
{
    [Authorize(Roles = StaffRoles.Admin)]
    public class StaffController : AdminControllerBase
    {
        private static readonly PasswordHasher<StaffUser> Hasher = new();

        public StaffController(MongoDBContext db) : base(db)
        {
        }

        [HttpGet]
        public async Task<IActionResult> Index(string? search, string? roleFilter, string? statusFilter, int page = 1)
        {
            var model = new StaffAccountsViewModel
            {
                Search = search?.Trim() ?? string.Empty,
                RoleFilter = roleFilter?.Trim() ?? string.Empty,
                StatusFilter = statusFilter?.Trim() ?? string.Empty,
                Page = page < 1 ? 1 : page,
                CurrentUserId = ObjectId.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
                    ? id
                    : null
            };

            var filters = new List<FilterDefinition<StaffUser>>();

            if (!string.IsNullOrEmpty(model.Search))
            {
                var rx = new BsonRegularExpression(System.Text.RegularExpressions.Regex.Escape(model.Search), "i");
                filters.Add(Builders<StaffUser>.Filter.Or(
                    Builders<StaffUser>.Filter.Regex(u => u.FullName, rx),
                    Builders<StaffUser>.Filter.Regex(u => u.Email, rx)));
            }

            if (!string.IsNullOrEmpty(model.RoleFilter) && StaffRoles.All.Contains(model.RoleFilter))
            {
                filters.Add(Builders<StaffUser>.Filter.Eq(u => u.Role, model.RoleFilter));
            }

            if (!string.IsNullOrEmpty(model.StatusFilter) && (model.StatusFilter == "Active" || model.StatusFilter == "blocked"))
            {
                filters.Add(Builders<StaffUser>.Filter.Regex(u => u.Status,
                    new BsonRegularExpression("^" + model.StatusFilter + "$", "i")));
            }

            var filter = filters.Count == 0 ? FilterDefinition<StaffUser>.Empty : Builders<StaffUser>.Filter.And(filters);

            model.TotalCount = (int)await Db.Users.CountDocumentsAsync(filter);

            if (model.TotalPages > 0 && model.Page > model.TotalPages)
            {
                model.Page = model.TotalPages;
            }

            var users = await Db.Users
                .Find(filter)
                .SortBy(u => u.FullName)
                .Skip((model.Page - 1) * model.PageSize)
                .Limit(model.PageSize)
                .ToListAsync();

            var activeAdmins = await Db.Users.Find(u => u.Role == StaffRoles.Admin && u.Status == "Active").ToListAsync();

            model.Rows = users.Select(u => new StaffRowViewModel
            {
                Id = u.Id,
                FullName = u.FullName,
                Email = u.Email,
                Role = u.Role,
                Status = u.Status,
                LastLoginAt = u.LastLoginAt,
                IsLastAdmin = u.Role == StaffRoles.Admin && activeAdmins.Count <= 1 && activeAdmins.Any(a => a.Id == u.Id)
            }).ToList();

            if (TempData["TempPassword"] is string temp)
            {
                model.TempPassword = temp;
                model.TempPasswordEmail = TempData["TempPasswordEmail"] as string;
            }

            return View(model);
        }

        [HttpGet]
        public IActionResult Create()
        {
            return View(new StaffCreateViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(StaffCreateViewModel model)
        {
            if (!StaffRoles.All.Contains(model.Role))
            {
                ModelState.AddModelError(nameof(model.Role), "Choose a role.");
            }

            var email = model.Email.Trim().ToLowerInvariant();

            if (await Db.Users.Find(u => u.Email == email).AnyAsync())
            {
                ModelState.AddModelError(nameof(model.Email), "That email already has an account.");
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var now = DateTime.UtcNow;
            var password = TemporaryPassword.Create();

            var staff = new StaffUser
            {
                FullName = model.FullName.Trim(),
                Email = email,
                Role = model.Role,
                Status = "Active",
                CreatedAt = now,
                UpdatedAt = now
            };

            staff.PasswordHash = Hasher.HashPassword(staff, password);

            await Db.Users.InsertOneAsync(staff);

            await WriteAuditAsync(
                AuditActions.CreateStaff,
                AuditEntities.User,
                staff.Id,
                $"Created {staff.Email} as {staff.Role}");

            TempData["TempPassword"] = password;
            TempData["TempPasswordEmail"] = staff.Email;
            TempData["StaffMessage"] = $"Account created for {staff.Email}.";

            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ResetPassword(string id)
        {
            if (!ObjectId.TryParse(id, out var staffId))
            {
                return BadRequest();
            }

            var staff = await Db.Users.Find(u => u.Id == staffId).FirstOrDefaultAsync();

            if (staff is null)
            {
                return NotFound();
            }

            if (IsCurrentUser(staffId))
            {
                TempData["StaffError"] = "Use Change password for your own account.";
                return RedirectToAction(nameof(Index));
            }

            var password = TemporaryPassword.Create();
            staff.PasswordHash = Hasher.HashPassword(staff, password);

            await Db.Users.UpdateOneAsync(
                u => u.Id == staffId,
                Builders<StaffUser>.Update
                    .Set(u => u.PasswordHash, staff.PasswordHash)
                    .Set(u => u.MustChangePassword, true)
                    .Set(u => u.SessionStamp, Guid.NewGuid().ToString("N"))
                    .Set(u => u.UpdatedAt, DateTime.UtcNow));

            await WriteAuditAsync(
                AuditActions.PasswordReset,
                AuditEntities.User,
                staffId,
                $"Reset password for {staff.FullName}");

            TempData["TempPassword"] = password;
            TempData["TempPasswordEmail"] = staff.Email;
            TempData["StaffMessage"] = $"Password reset for {staff.Email}. They must change it at the next sign-in.";

            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SetRole(string id, string role)
        {
            if (!ObjectId.TryParse(id, out var staffId) || !StaffRoles.All.Contains(role))
            {
                return BadRequest();
            }

            var staff = await Db.Users.Find(u => u.Id == staffId).FirstOrDefaultAsync();

            if (staff is null)
            {
                return NotFound();
            }

            if (IsCurrentUser(staffId) && role != StaffRoles.Admin)
            {
                TempData["StaffError"] = "You cannot change your own role.";
                return RedirectToAction(nameof(Index));
            }

            if (staff.Role == StaffRoles.Admin && role != StaffRoles.Admin && await IsLastActiveAdminAsync(staffId))
            {
                TempData["StaffError"] = "This is the last admin. Make someone else an admin first.";
                return RedirectToAction(nameof(Index));
            }

            if (staff.Role == role)
            {
                return RedirectToAction(nameof(Index));
            }

            await Db.Users.UpdateOneAsync(
                u => u.Id == staffId,
                Builders<StaffUser>.Update
                    .Set(u => u.Role, role)
                    .Set(u => u.UpdatedAt, DateTime.UtcNow));

            await WriteAuditAsync(
                AuditActions.UpdateRole,
                AuditEntities.User,
                staffId,
                $"{staff.Email}: {staff.Role} -> {role}");

            TempData["StaffMessage"] = $"{staff.Email} is now {role}.";

            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SetStatus(string id, string status)
        {
            if (!ObjectId.TryParse(id, out var staffId) || (status != "Active" && status != "blocked"))
            {
                return BadRequest();
            }

            var staff = await Db.Users.Find(u => u.Id == staffId).FirstOrDefaultAsync();

            if (staff is null)
            {
                return NotFound();
            }

            if (IsCurrentUser(staffId) && status == "blocked")
            {
                TempData["StaffError"] = "You cannot block your own account.";
                return RedirectToAction(nameof(Index));
            }

            if (staff.Role == StaffRoles.Admin && status == "blocked" && await IsLastActiveAdminAsync(staffId))
            {
                TempData["StaffError"] = "This is the last admin. Make someone else an admin first.";
                return RedirectToAction(nameof(Index));
            }

            await Db.Users.UpdateOneAsync(
                u => u.Id == staffId,
                Builders<StaffUser>.Update
                    .Set(u => u.Status, status)
                    .Set(u => u.UpdatedAt, DateTime.UtcNow));

            await WriteAuditAsync(
                AuditActions.UpdateStatus,
                AuditEntities.User,
                staffId,
                $"{staff.Email}: {status}");

            TempData["StaffMessage"] = status == "blocked"
                ? $"{staff.Email} is blocked and cannot sign in."
                : $"{staff.Email} can sign in again.";

            return RedirectToAction(nameof(Index));
        }

        private bool IsCurrentUser(ObjectId staffId)
        {
            return ObjectId.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) && id == staffId;
        }

        private async Task<bool> IsLastActiveAdminAsync(ObjectId staffId)
        {
            var admins = await Db.Users
                .Find(u => u.Role == StaffRoles.Admin && u.Status == "Active")
                .ToListAsync();

            return admins.Count <= 1 && admins.Any(a => a.Id == staffId);
        }
    }
}
