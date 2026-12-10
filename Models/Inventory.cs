using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace AutoBooks.Models
{
    public class Inventory
    {
        [BsonId]
        public ObjectId Id { get; set; }

        [BsonElement("bookId")]
        public ObjectId BookId { get; set; }

        [BsonElement("totalCopies")]
        public int TotalCopies { get; set; }

        [BsonElement("availableCount")]
        public int AvailableCount { get; set; }

        [BsonElement("onLoanCount")]
        public int OnLoanCount { get; set; }

        [BsonElement("minimumStockLevel")]
        public int MinimumStockLevel { get; set; } = 2;

        [BsonElement("shelfLocation")]
        public string ShelfLocation { get; set; } = string.Empty;

        [BsonElement("lastRestockedAt")]
        public DateTime? LastRestockedAt { get; set; }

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
