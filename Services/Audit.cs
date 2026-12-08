using AutoBooks.Data;
using AutoBooks.Models;
using MongoDB.Bson;

namespace AutoBooks.Services
{
    public static class Audit
    {
        public static Task WriteAsync(
            MongoDBContext db,
            string actor,
            string action,
            string entityType,
            ObjectId? entityId,
            string? details,
            string? ipAddress)
        {
            return db.AuditLogs.InsertOneAsync(new AuditLog
            {
                ActorName = actor,
                Action = action,
                EntityType = entityType,
                EntityId = entityId,
                Details = details,
                IpAddress = ipAddress,
                CreatedAt = DateTime.UtcNow
            });
        }
    }
}
