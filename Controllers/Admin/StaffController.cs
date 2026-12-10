using AutoBooks.Data;
using AutoBooks.Models;
using AutoBooks.Services;
using AutoBooks.ViewModels.Admin;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using MongoDB.Bson;
using MongoDB.Driver;
using System.Security.Claims;

namespace AutoBooks.Controllers.Admin
{
    [Authorize(Roles = StaffRoles.Admin)]
    public class StaffController : AdminControllerBase
    {
        private static readonly PasswordHasher<StaffUser> Hasher = new();

        private readonly FormTokenService _tokens;

        public StaffController(MongoDBContext db, FormTokenService tokens) : base(db)
        {
            _tokens = tokens;
        }

        [HttpGet]
        [EnableRateLimiting("staff-search")]
        public async Task<IActionResult> Index(string? search, string? roleFilter, string? statusFilter, string? show, int page = 1)
        {
            var model = new StaffAccountsViewModel
            {
                Search = SearchLimits.Cap(search),
                RoleFilter = roleFilter?.Trim() ?? string.Empty,
                StatusFilter = statusFilter?.Trim() ?? string.Empty,
                Show = ArchiveView.Normalize(show),
                Page = SearchLimits.CapPage(page),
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

            if (model.Show == ArchiveView.Active)
                filters.Add(Builders<StaffUser>.Filter.Ne(u => u.IsArchived, true));
            else if (model.Show == ArchiveView.Archived)
                filters.Add(Builders<StaffUser>.Filter.Eq(u => u.IsArchived, true));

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

            var activeAdmins = await Db.Users.Find(u => u.Role == StaffRoles.Admin && u.Status == "Active" && !u.IsArchived).ToListAsync();

            model.Rows = users.Select(u => new StaffRowViewModel
            {
                Id = u.Id,
                FullName = u.FullName,
                Email = u.Email,
                Role = u.Role,
                Status = u.Status,
                BlockedReason = u.BlockedReason,
                IsArchived = u.IsArchived,
                ArchiveReason = u.ArchiveReason,
                LastLoginAt = u.LastLoginAt,
                IsLastAdmin = u.Role == StaffRoles.Admin && activeAdmins.Count <= 1 && activeAdmins.Any(a => a.Id == u.Id)
            }).ToList();

            if (TempData["TempPassword"] is string temp)
            {
                model.TempPassword = temp;
                model.TempPasswordEmail = TempData["TempPasswordEmail"] as string;
            }

            foreach (var row in model.Rows)
                row.FormToken = await _tokens.IssueAsync();

            ViewData["FormToken"] = await _tokens.IssueAsync();
            return await PartialHelper.PartialOrView(this, "_StaffResults", model);
        }

        [HttpGet]
        public async Task<IActionResult> Create()
        {
            return View(new StaffCreateViewModel { FormToken = await _tokens.IssueAsync() });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(StaffCreateViewModel model)
        {
            if (!await _tokens.TryConsumeAsync(model.FormToken))
            {
                TempData["StaffMessage"] = "This was already done.";
                return RedirectToAction(nameof(Index));
            }
            model.FormToken = await _tokens.IssueAsync();

            if (!StaffRoles.All.Contains(model.Role))
            {
                ModelState.AddModelError(nameof(model.Role), "Choose a role.");
            }

            model.FullName = PersonName.Clean(model.FullName);
            if (!PersonName.IsValid(model.FullName))
            {
                ModelState.AddModelError(nameof(model.FullName), PersonName.Message);
            }

            var email = (model.Email ?? string.Empty).Trim().ToLowerInvariant();

            if (!System.Text.RegularExpressions.Regex.IsMatch(email, @"^[^@\s]+@(autobooks\.ph|gmail\.com)$"))
            {
                ModelState.AddModelError(nameof(model.Email), "Use an @autobooks.ph or @gmail.com email.");
            }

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
        public async Task<IActionResult> ResetPassword(string id, string? formToken)
        {
            if (!await _tokens.TryConsumeAsync(formToken))
            {
                TempData["StaffMessage"] = "This was already done.";
                return RedirectToAction(nameof(Index));
            }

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
        public async Task<IActionResult> SetRole(string id, string role, string? formToken)
        {
            if (!await _tokens.TryConsumeAsync(formToken))
            {
                TempData["StaffMessage"] = "This was already done.";
                return RedirectToAction(nameof(Index));
            }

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
                TempData["StaffError"] = "You cannot demote the last remaining admin.";
                return RedirectToAction(nameof(Index));
            }

            if (string.Equals(staff.Role, role, StringComparison.OrdinalIgnoreCase))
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
                $"Role Changed: {staff.FullName} ({staff.Email}): {staff.Role} -> {role}");

            TempData["StaffMessage"] = $"Role changed to {role.ToDisplayName()}.";

            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SetStatus(string id, string status, string? formToken, string? blockReason, string? blockReasonOther)
        {
            if (!await _tokens.TryConsumeAsync(formToken))
            {
                TempData["StaffMessage"] = "This was already done.";
                return RedirectToAction(nameof(Index));
            }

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

            string? reason = null;
            if (status == "blocked")
            {
                if (string.IsNullOrWhiteSpace(blockReason))
                {
                    TempData["StaffError"] = "Choose a reason for blocking this account.";
                    return RedirectToAction(nameof(Index));
                }
                if (blockReason == BlockReasons.Other)
                {
                    var t = (blockReasonOther ?? string.Empty).Trim();
                    if (t.Length < 5)
                    {
                        TempData["StaffError"] = "Tell us why this account is blocked (at least 5 characters).";
                        return RedirectToAction(nameof(Index));
                    }
                    reason = t;
                }
                else reason = blockReason.Trim();
            }

            var upd = Builders<StaffUser>.Update
                .Set(u => u.Status, status)
                .Set(u => u.BlockedReason, status == "blocked" ? reason : null)
                .Set(u => u.UpdatedAt, DateTime.UtcNow);
            await Db.Users.UpdateOneAsync(u => u.Id == staffId, upd);

            await WriteAuditAsync(
                status == "blocked" ? AuditActions.Block : AuditActions.Unblock,
                AuditEntities.User,
                staffId,
                status == "blocked"
                    ? $"{staff.Email} blocked \u2014 {reason}"
                    : $"{staff.Email} unblocked");

            TempData["StaffMessage"] = status == "blocked"
                ? $"{staff.Email} is blocked and cannot sign in."
                : $"{staff.Email} can sign in again.";

            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Archive(string id, string? formToken, string? archiveReason)
        {
            if (!await _tokens.TryConsumeAsync(formToken))
            {
                TempData["StaffMessage"] = "This was already done.";
                return RedirectToAction(nameof(Index));
            }
            if (!ObjectId.TryParse(id, out var staffId))
            {
                return NotFound();
            }

            var staff = await Db.Users.Find(u => u.Id == staffId).FirstOrDefaultAsync();

            if (staff is null)
            {
                return NotFound();
            }

            if (IsCurrentUser(staffId))
            {
                TempData["StaffError"] = "You cannot archive your own account.";
                return RedirectToAction(nameof(Index));
            }

            if (staff.Role == StaffRoles.Admin && await IsLastActiveAdminAsync(staffId))
            {
                TempData["StaffError"] = "This is the last admin. Make someone else an admin first.";
                return RedirectToAction(nameof(Index));
            }

            var reason = string.IsNullOrWhiteSpace(archiveReason) ? null : archiveReason.Trim();

            await Db.Users.UpdateOneAsync(u => u.Id == staffId, Builders<StaffUser>.Update
                .Set(u => u.IsArchived, true)
                .Set(u => u.ArchivedAt, DateTime.UtcNow)
                .Set(u => u.ArchivedBy, StaffName)
                .Set(u => u.ArchiveReason, reason)
                .Set(u => u.UpdatedAt, DateTime.UtcNow));

            await WriteAuditAsync(
                AuditActions.Archive,
                AuditEntities.User,
                staffId,
                $"Staff archived: {staff.Email}" + (reason is null ? string.Empty : $" (reason: {reason})"));

            TempData["StaffMessage"] = $"{staff.Email} is archived and cannot sign in.";

            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Restore(string id, string? formToken)
        {
            if (!await _tokens.TryConsumeAsync(formToken))
            {
                TempData["StaffMessage"] = "This was already done.";
                return RedirectToAction(nameof(Index));
            }
            if (!ObjectId.TryParse(id, out var staffId))
            {
                return NotFound();
            }

            var staff = await Db.Users.Find(u => u.Id == staffId).FirstOrDefaultAsync();

            if (staff is null)
            {
                return NotFound();
            }

            await Db.Users.UpdateOneAsync(u => u.Id == staffId, Builders<StaffUser>.Update
                .Set(u => u.IsArchived, false)
                .Set(u => u.ArchivedAt, (DateTime?)null)
                .Set(u => u.ArchivedBy, (string?)null)
                .Set(u => u.ArchiveReason, (string?)null)
                .Set(u => u.UpdatedAt, DateTime.UtcNow));

            await WriteAuditAsync(
                AuditActions.Restore,
                AuditEntities.User,
                staffId,
                $"Staff restored: {staff.Email}");

            TempData["StaffMessage"] = $"{staff.Email} is restored.";

            return RedirectToAction(nameof(Index));
        }

        private bool IsCurrentUser(ObjectId staffId)
        {
            return ObjectId.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) && id == staffId;
        }

        private async Task<bool> IsLastActiveAdminAsync(ObjectId staffId)
        {
            var admins = await Db.Users
                .Find(u => u.Role == StaffRoles.Admin && u.Status == "Active" && !u.IsArchived)
                .ToListAsync();

            return admins.Count <= 1 && admins.Any(a => a.Id == staffId);
        }
    }
}
