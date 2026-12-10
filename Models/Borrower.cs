using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace AutoBooks.Models
{
    public class Borrower
    {
        [BsonId]
        public ObjectId Id { get; set; }

        [BsonElement("fullName")]
        public string FullName { get; set; } = string.Empty;

        [BsonElement("studentId")]
        public string StudentId { get; set; } = string.Empty;

        [BsonElement("course")]
        public string Course { get; set; } = string.Empty;

        [BsonElement("contact")]
        public string Contact { get; set; } = string.Empty;

        [BsonElement("blockedReason")]
        public string? BlockedReason { get; set; }

        [BsonElement("status")]
        public string Status { get; set; } = "Active";

        [BsonElement("createdAt")]
        public DateTime CreatedAt { get; set; }
    [BsonElement("isArchived")]
        public bool IsArchived { get; set; }

        [BsonElement("archivedAt")]
        public DateTime? ArchivedAt { get; set; }

        [BsonElement("archivedBy")]
        public string? ArchivedBy { get; set; }

        [BsonElement("archiveReason")]
        public string? ArchiveReason { get; set; }

    }
}
