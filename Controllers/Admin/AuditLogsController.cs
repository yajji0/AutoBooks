using AutoBooks.Data;
using AutoBooks.Models;
using AutoBooks.Services;
using AutoBooks.ViewModels.Admin;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using MongoDB.Bson;
using MongoDB.Driver;
using System.Text.RegularExpressions;

namespace AutoBooks.Controllers.Admin
{
    public class AuditLogsController : AdminControllerBase
    {
        public AuditLogsController(MongoDBContext db) : base(db)
        {
        }

        [HttpGet]
        [Authorize(Roles = StaffRoles.Admin)]
        [EnableRateLimiting("staff-search")]
        public async Task<IActionResult> Index(string? actionFilter, string? entityFilter, int page = 1)
        {
            var model = new AuditLogListViewModel
            {
                ActionFilter = SearchLimits.Cap(actionFilter),
                EntityTypeFilter = SearchLimits.Cap(entityFilter),
                Page = SearchLimits.CapPage(page)
            };

            var actions = await Db.AuditLogs.Distinct<string>("action", FilterDefinition<AuditLog>.Empty).ToListAsync();
            var entities = await Db.AuditLogs.Distinct<string>("entityType", FilterDefinition<AuditLog>.Empty).ToListAsync();

            model.Actions = actions
                .Where(a => !string.IsNullOrWhiteSpace(a))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(a => a.ToDisplayName(), StringComparer.OrdinalIgnoreCase)
                .ToList();

            model.Entities = entities
                .Where(e => !string.IsNullOrWhiteSpace(e))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(e => e.ToEntityDisplayName(), StringComparer.OrdinalIgnoreCase)
                .ToList();

            var filters = new List<FilterDefinition<AuditLog>>();

            if (!string.IsNullOrEmpty(model.ActionFilter))
            {
                filters.Add(Builders<AuditLog>.Filter.Regex(
                    l => l.Action,
                    new BsonRegularExpression($"^{Regex.Escape(model.ActionFilter)}$", "i")));
            }

            if (!string.IsNullOrEmpty(model.EntityTypeFilter))
            {
                filters.Add(Builders<AuditLog>.Filter.Regex(
                    l => l.EntityType,
                    new BsonRegularExpression($"^{Regex.Escape(model.EntityTypeFilter)}$", "i")));
            }

            var filter = filters.Count == 0
                ? Builders<AuditLog>.Filter.Empty
                : Builders<AuditLog>.Filter.And(filters);

            model.TotalCount = (int)await Db.AuditLogs.CountDocumentsAsync(filter);

            if (model.TotalPages > 0 && model.Page > model.TotalPages)
            {
                model.Page = model.TotalPages;
            }

            var logs = await Db.AuditLogs
                .Find(filter)
                .SortByDescending(l => l.CreatedAt)
                .Skip((model.Page - 1) * model.PageSize)
                .Limit(model.PageSize)
                .ToListAsync();

            model.Logs = logs.Select(l => new AuditRowViewModel
            {
                Id = l.Id,
                ActorName = string.IsNullOrEmpty(l.ActorName) ? "System" : l.ActorName,
                Action = l.Action,
                EntityType = l.EntityType,
                Details = l.Details ?? string.Empty,
                IpAddress = l.IpAddress,
                CreatedAt = l.CreatedAt
            }).ToList();

            return await PartialHelper.PartialOrView(this, "_AuditResults", model);
        }
    }
}
