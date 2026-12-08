using AutoBooks.Data;
using AutoBooks.Models;
using AutoBooks.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Bson;
using MongoDB.Driver;
using System.Security.Claims;

namespace AutoBooks.Controllers.Admin
{
    // Both roles can use this base. Put [Authorize(Roles = StaffRoles.Admin)] on admin-only actions.
    [Authorize(Roles = StaffRoles.Staff)]
    public abstract class AdminControllerBase : Controller
    {
        protected readonly MongoDBContext Db;

        protected AdminControllerBase(MongoDBContext db)
        {
            Db = db;
        }

        protected async Task<StaffUser?> CurrentStaffAsync()
        {
            var id = User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (!ObjectId.TryParse(id, out var staffId))
            {
                return null;
            }

            return await Db.Users.Find(u => u.Id == staffId).FirstOrDefaultAsync();
        }

        protected string StaffName => User.Identity?.Name ?? "staff";

        protected string? ClientIp => HttpContext.Connection.RemoteIpAddress?.ToString();

        protected Task WriteAuditAsync(string action, string entityType, ObjectId? entityId, string? details)
        {
            return Audit.WriteAsync(Db, StaffName, action, entityType, entityId, details, ClientIp);
        }
    }
}
