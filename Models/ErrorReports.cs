using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace AutoBooks.Models
{
    public class ErrorReports
    {
        [BsonId]
        public ObjectId Id { get; set; }

        [BsonElement("reporterName")]
        public string ReporterName { get; set; } = string.Empty;

        [BsonElement("title")]
        public string Title { get; set; } = string.Empty;

        [BsonElement("description")]
        public string Description { get; set; } = string.Empty;

        [BsonElement("severity")]
        public string Severity { get; set; } = "medium";

        [BsonElement("status")]
        public string Status { get; set; } = "open";

        [BsonElement("createdAt")]
        public DateTime CreatedAt { get; set; }

        [BsonElement("resolvedAt")]
        public DateTime? ResolvedAt { get; set; }

        [BsonElement("resolvedBy")]
        public string? ResolvedBy { get; set; }

        [BsonElement("resolutionNotes")]
        public string? ResolutionNotes { get; set; }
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
