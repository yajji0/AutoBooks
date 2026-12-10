using AutoBooks.Data;
using AutoBooks.Models;
using MongoDB.Bson;
using MongoDB.Driver;
using System.Text.RegularExpressions;

namespace AutoBooks.Services;

public record BorrowerDuplicateGroup(string StudentId, IReadOnlyList<Borrower> Records);

public record BorrowerMergePlan(ObjectId KeepId, Borrower Keep, Borrower Latest, IReadOnlyList<ObjectId> RemoveIds);

public static class BorrowerIdentity
{
    public static string Normalize(string? studentId) =>
        (studentId ?? string.Empty).Trim().ToUpperInvariant();

    public static async Task<Borrower?> FindAsync(MongoDBContext db, string? studentId)
    {
        var key = Normalize(studentId);

        if (key.Length == 0)
        {
            return null;
        }

        var rx = new BsonRegularExpression("^" + Regex.Escape(key) + "$", "i");
        return await db.Borrowers.Find(Builders<Borrower>.Filter.Regex(b => b.StudentId, rx)).FirstOrDefaultAsync();
    }

    public static async Task<List<BorrowerDuplicateGroup>> FindDuplicatesAsync(MongoDBContext db)
    {
        var all = await db.Borrowers.Find(Builders<Borrower>.Filter.Ne(b => b.IsArchived, true)).ToListAsync();

        return all
            .Where(b => Normalize(b.StudentId).Length > 0)
            .GroupBy(b => Normalize(b.StudentId))
            .Where(g => g.Count() > 1)
            .Select(g => new BorrowerDuplicateGroup(
                g.Key,
                g.OrderBy(b => b.CreatedAt).ThenBy(b => b.Id).ToList()))
            .OrderBy(g => g.StudentId)
            .ToList();
    }

    public static async Task<bool> TryEnsureUniqueIndexAsync(MongoDBContext db)
    {
        try
        {
            await db.Borrowers.Indexes.CreateOneAsync(new CreateIndexModel<Borrower>(
                Builders<Borrower>.IndexKeys.Ascending(b => b.StudentId),
                new CreateIndexOptions<Borrower>
                {
                    Name = "studentId_unique",
                    Unique = true,
                    Collation = new Collation("en", strength: CollationStrength.Secondary),
                    PartialFilterExpression = Builders<Borrower>.Filter.And(
                        Builders<Borrower>.Filter.Gt(b => b.StudentId, string.Empty),
                        Builders<Borrower>.Filter.Ne(b => b.IsArchived, true))
                }));

            return true;
        }
        catch (MongoCommandException)
        {
            return false;
        }
    }

    public static BorrowerMergePlan Plan(BorrowerDuplicateGroup group)
    {
        var keep = group.Records[0];
        var latest = group.Records.OrderByDescending(b => b.CreatedAt).ThenByDescending(b => b.Id).First();
        var removeIds = group.Records.Skip(1).Select(b => b.Id).ToList();

        return new BorrowerMergePlan(keep.Id, keep, latest, removeIds);
    }

    public static async Task MergeAsync(MongoDBContext db, BorrowerDuplicateGroup group, string actor)
    {
        var plan = Plan(group);
        var keep = plan.Keep;
        var latest = plan.Latest;

        static string Preferred(string newest, string saved) =>
            string.IsNullOrWhiteSpace(newest) ? saved : newest;

        await db.Borrowers.UpdateOneAsync(b => b.Id == keep.Id, Builders<Borrower>.Update
            .Set(b => b.StudentId, group.StudentId)
            .Set(b => b.FullName, string.IsNullOrWhiteSpace(keep.FullName) ? latest.FullName : keep.FullName)
            .Set(b => b.Contact, Preferred(latest.Contact, keep.Contact))
            .Set(b => b.Course, Preferred(latest.Course, keep.Course)));

        foreach (var extraId in plan.RemoveIds)
        {
            await db.Loans.UpdateManyAsync(
                l => l.BorrowerId == extraId,
                Builders<Loan>.Update.Set(l => l.BorrowerId, keep.Id));

            // Archive, not delete: kept hidden, with reason. StudentId is cleared so
            // the unique index does not block the kept record.
            var merged = await db.Borrowers.Find(b => b.Id == extraId).FirstOrDefaultAsync();
            var archivedName = merged?.FullName ?? string.Empty;
            await db.Borrowers.UpdateOneAsync(b => b.Id == extraId, Builders<Borrower>.Update
                .Set(b => b.IsArchived, true)
                .Set(b => b.ArchivedAt, DateTime.UtcNow)
                .Set(b => b.ArchivedBy, actor)
                .Set(b => b.ArchiveReason, $"Merged into {keep.FullName}")
                .Set(b => b.StudentId, string.Empty));
        }

        await Audit.WriteAsync(
            db,
            actor,
            AuditActions.Update,
            AuditEntities.Borrower,
            keep.Id,
            $"Merged {group.Records.Count} records for student ID {group.StudentId} into one borrower",
            null);
    }
}
