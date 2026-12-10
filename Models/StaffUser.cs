using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace AutoBooks.Models
{
    public class StaffUser
    {
        [BsonId]
        public ObjectId Id { get; set; }

        [BsonElement("fullName")]
        public string FullName { get; set; } = string.Empty;

        [BsonElement("email")]
        public string Email { get; set; } = string.Empty;

        [BsonElement("passwordHash")]
        public string PasswordHash { get; set; } = string.Empty;

        [BsonElement("phone")]
        public string PhoneNumber { get; set; } = string.Empty;

        [BsonElement("lastLoginAt")]
        public DateTime LastLoginAt { get; set; }

        [BsonElement("role")]
        public string Role { get; set; } = "librarian";

        [BsonElement("blockedReason")]
        public string? BlockedReason { get; set; }

        [BsonElement("status")]
        public string Status { get; set; } = "Active";

        [BsonElement("mustChangePassword")]
        public bool MustChangePassword { get; set; }

        // Changes on each password reset, so old cookies stop working.
        [BsonElement("sessionStamp")]
        public string SessionStamp { get; set; } = string.Empty;

        [BsonElement("createdAt")]
        public DateTime CreatedAt { get; set; }

        [BsonElement("updatedAt")]
        public DateTime UpdatedAt { get; set; }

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
