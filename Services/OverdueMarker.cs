using AutoBooks.Data;
using AutoBooks.Models;
using MongoDB.Bson;
using MongoDB.Driver;

namespace AutoBooks.Services;

public static class OverdueMarker
{
    // One marking run. Used by the cron endpoint, on-demand page loads, and the local background service.
    public static async Task<int> MarkAsync(MongoDBContext db, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var loans = await db.Loans.Find(l => l.ReturnedAt == null && l.Status != "overdue").ToListAsync(ct);
        var overdueIds = loans.Where(l => UtcDate.AsUtc(l.DueAt) < now).Select(l => l.Id).ToList();
        if (overdueIds.Count > 0)
        {
            await db.Loans.UpdateManyAsync(
                Builders<Loan>.Filter.In(l => l.Id, overdueIds),
                Builders<Loan>.Update.Set(l => l.Status, "overdue"),
                cancellationToken: ct);
        }
        return overdueIds.Count;
    }

    // Runs at most once every 10 minutes. Last run time is in MongoDB, so it survives cold starts.
    public static async Task MarkIfDueAsync(MongoDBContext db)
    {
        var col = db.AppState;
        var doc = await col.Find(d => d["_id"] == "overdue_last_run").FirstOrDefaultAsync();
        var now = DateTime.UtcNow;
        if (doc != null && doc.TryGetValue("at", out var v) && v.BsonType == BsonType.DateTime && now - ((BsonDateTime)v).ToUniversalTime() < TimeSpan.FromMinutes(10))
        {
            return;
        }
        await col.ReplaceOneAsync(d => d["_id"] == "overdue_last_run",
            new BsonDocument { ["_id"] = "overdue_last_run", ["at"] = now },
            new ReplaceOptions { IsUpsert = true });
        await MarkAsync(db);
    }
}
