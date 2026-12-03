using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace AutoBooks.Models
{
    public class Inventory
    {
        [BsonId]
        public ObjectId Id { get; set; }

        [BsonElement("branchId")]
        public ObjectId BranchId { get; set; }

        [BsonElement("bookId")]
        public ObjectId BookId { get; set; }

        [BsonElement("totalCopies")]
        public int TotalCopies { get; set; }

        [BsonElement("availableCount")]
        public int AvailableCount { get; set; }

        [BsonElement("reservedCount")]
        public int ReservedCount { get; set; }

        [BsonElement("onLoanCount")]
        public int OnLoanCount { get; set; }

        [BsonElement("shelfLocation")]
        public string ShelfLocation { get; set; } = string.Empty;

        [BsonElement("reorderThreshold")]
        public int ReorderThreshold { get; set; }

        [BsonElement("lastRestockedAt")]
        public DateTime? LastRestockedAt { get; set; }

        [BsonElement("lastCountedAt")]
        public DateTime? LastCountedAt { get; set; }

        [BsonElement("createdAt")]
        public DateTime CreatedAt { get; set; }

        [BsonElement("updatedAt")]
        public DateTime UpdatedAt { get; set; }
    }
}
