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
    // Staff accounts are an admin-only job: creating logins, changing roles, blocking people.
    [Authorize(Roles = StaffRoles.Admin)]
    public class StaffController : AdminControllerBase
    {
        private static readonly PasswordHasher<StaffUser> Hasher = new();

        public StaffController(MongoDBContext db) : base(db)
        {
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var users = await Db.Users.Find(_ => true).SortBy(u => u.FullName).ToListAsync();

            var model = new StaffAccountsViewModel
            {
                CurrentUserId = ObjectId.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
                    ? id
                    : null,
                Rows = users.Select(u => new StaffRowViewModel
                {
                    Id = u.Id,
                    FullName = u.FullName,
                    Email = u.Email,
                    Role = u.Role,
                    Status = u.Status,
                    LastLoginAt = u.LastLoginAt
                }).ToList()
            };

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
            var password = "Temp-" + Guid.NewGuid().ToString("N")[..8];

            var staff = new StaffUser
            {
                FullName = model.FullName.Trim(),
                Email = email,
                Role = model.Role,
                Status = "active",
                CreatedAt = now,
                UpdatedAt = now
            };

            staff.PasswordHash = Hasher.HashPassword(staff, password);

            await Db.Users.InsertOneAsync(staff);

            await WriteAuditAsync(
                "create-staff",
                "user",
                staff.Id,
                $"Created {staff.Email} as {staff.Role}");

            TempData["TempPassword"] = password;
            TempData["TempPasswordEmail"] = staff.Email;
            TempData["StaffMessage"] = $"Account created for {staff.Email}.";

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
                "update-role",
                "user",
                staffId,
                $"{staff.Email}: {staff.Role} -> {role}");

            TempData["StaffMessage"] = $"{staff.Email} is now {role}.";

            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SetStatus(string id, string status)
        {
            if (!ObjectId.TryParse(id, out var staffId) || (status != "active" && status != "blocked"))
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
                "update-status",
                "user",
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
                .Find(u => u.Role == StaffRoles.Admin && u.Status == "active")
                .ToListAsync();

            return admins.Count <= 1 && admins.Any(a => a.Id == staffId);
        }
    }
}
