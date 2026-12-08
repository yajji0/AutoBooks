using AutoBooks.Data;
using AutoBooks.Services;
using AutoBooks.ViewModels.Admin;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Driver;

namespace AutoBooks.Controllers.Admin
{
    public class AuditLogsController : AdminControllerBase
    {
        public AuditLogsController(MongoDBContext db) : base(db)
        {
        }

        [HttpGet]
        [Authorize(Roles = StaffRoles.Admin)]
        public async Task<IActionResult> Index(string? actionFilter, string? entityFilter)
        {
            var model = new AuditLogListViewModel
            {
                ActionFilter = actionFilter?.Trim() ?? string.Empty,
                EntityTypeFilter = entityFilter?.Trim() ?? string.Empty
            };

            var logs = await Db.AuditLogs
                .Find(_ => true)
                .SortByDescending(l => l.CreatedAt)
                .Limit(200)
                .ToListAsync();

            if (!string.IsNullOrEmpty(model.ActionFilter))
            {
                logs = logs
                    .Where(l => string.Equals(l.Action, model.ActionFilter, StringComparison.OrdinalIgnoreCase))
                    .ToList();
            }

            if (!string.IsNullOrEmpty(model.EntityTypeFilter))
            {
                logs = logs
                    .Where(l => string.Equals(l.EntityType, model.EntityTypeFilter, StringComparison.OrdinalIgnoreCase))
                    .ToList();
            }

            model.Logs = logs.Select(l => new AuditRowViewModel
            {
                Id = l.Id,
                ActorName = string.IsNullOrEmpty(l.ActorName) ? "system" : l.ActorName,
                Action = l.Action,
                EntityType = l.EntityType,
                Details = l.Details ?? string.Empty,
                IpAddress = l.IpAddress,
                CreatedAt = l.CreatedAt
            }).ToList();

            return View(model);
        }
    }
}
