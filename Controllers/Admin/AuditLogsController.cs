using AutoBooks.Data;
using AutoBooks.Models;
using AutoBooks.ViewModels.Admin;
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
        public async Task<IActionResult> Index(string? action, string? entityType)
        {
            var model = new AuditLogListViewModel
            {
                ActionFilter = action?.Trim() ?? string.Empty,
                EntityTypeFilter = entityType?.Trim() ?? string.Empty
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

            var actorIds = logs
                .Where(l => l.ActorUserId is not null)
                .Select(l => l.ActorUserId!.Value)
                .Distinct()
                .ToList();

            var actors = await Db.Users.Find(Builders<ApplicationUser>.Filter.In(u => u.Id, actorIds)).ToListAsync();
            var actorLookup = actors.ToDictionary(a => a.Id);

            model.Logs = logs.Select(l => new AuditRowViewModel
            {
                Id = l.Id,
                ActorName = l.ActorUserId is null
                    ? "system"
                    : actorLookup.GetValueOrDefault(l.ActorUserId.Value)?.FullName ?? "unknown",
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
