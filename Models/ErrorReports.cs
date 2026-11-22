using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace AutoBooks.Models
{
    public class ErrorReports
    {
        [BsonId]
        public ObjectId Id { get; set; }

        [BsonElement("reporterUserId")]
        public ObjectId? ReporterUserId { get; set; }

        [BsonElement("title")]
        public string Title { get; set; } = string.Empty;

        [BsonElement("description")]
        public string Description { get; set; } = string.Empty;

        [BsonElement("severity")]
        public string Severity { get; set; } = "medium";

        [BsonElement("status")]
        public string Status { get; set; } = "open";

        [BsonElement("assignedToUserId")]
        public ObjectId? AssignedToUserId { get; set; }

        [BsonElement("createdAt")]
        public DateTime CreatedAt { get; set; }

        [BsonElement("resolvedAt")]
        public DateTime? ResolvedAt { get; set; }

        [BsonElement("resolutionNotes")]
        public string? ResolutionNotes { get; set; }
    }
}
