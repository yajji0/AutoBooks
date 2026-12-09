using AutoBooks.Data;
using AutoBooks.Models;
using MongoDB.Bson;
using MongoDB.Driver;
using System.Text.RegularExpressions;

namespace AutoBooks.Services;

public record BorrowerDuplicateGroup(string StudentId, IReadOnlyList<Borrower> Records);

public record BorrowerMergePlan(ObjectId KeepId, Borrower Keep, Borrower Latest, IReadOnlyList<ObjectId> RemoveIds);

// A student ID is the one identity of a borrower: trimmed, upper case, unique.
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

    // Groups of borrowers that share one normalised student ID. Oldest record first.
    public static async Task<List<BorrowerDuplicateGroup>> FindDuplicatesAsync(MongoDBContext db)
    {
        var all = await db.Borrowers.Find(FilterDefinition<Borrower>.Empty).ToListAsync();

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
                    // Case-insensitive, so "s123" and "S123" are the same student.
                    Collation = new Collation("en", strength: CollationStrength.Secondary),
                    // Legacy rows with no student ID must not block the index.
                    PartialFilterExpression = Builders<Borrower>.Filter.Gt(b => b.StudentId, string.Empty)
                }));

            return true;
        }
        catch (MongoCommandException)
        {
            return false;
        }
    }

    // The oldest record stays. Every other record goes, and its loans move to the kept one.
    public static BorrowerMergePlan Plan(BorrowerDuplicateGroup group)
    {
        var keep = group.Records[0];
        var latest = group.Records.OrderByDescending(b => b.CreatedAt).ThenByDescending(b => b.Id).First();
        var removeIds = group.Records.Skip(1).Select(b => b.Id).ToList();

        return new BorrowerMergePlan(keep.Id, keep, latest, removeIds);
    }

    // Merges one group into its oldest record. The newest contact and course win.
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

            await db.Borrowers.DeleteOneAsync(b => b.Id == extraId);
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
