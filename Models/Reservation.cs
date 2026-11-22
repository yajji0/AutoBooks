using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace AutoBooks.Models
{
    public class Reservation
    {
        [BsonId]
        public ObjectId Id { get; set; }

        [BsonElement("userId")]
        public ObjectId UserId { get; set; }

        [BsonElement("inventoryId")]
        public ObjectId InventoryId { get; set; }

        [BsonElement("bookId")]
        public ObjectId BookId { get; set; }

        [BsonElement("branchId")]
        public ObjectId BranchId { get; set; }

        [BsonElement("status")]
        public string Status { get; set; } = "pending";

        [BsonElement("reservedAt")]
        public DateTime ReservedAt { get; set; }

        [BsonElement("expiresAt")]
        public DateTime ExpiresAt { get; set; }

        [BsonElement("pickedUpAt")]
        public DateTime? PickedUpAt { get; set; }

        [BsonElement("cancelledAt")]
        public DateTime? CancelledAt { get; set; }

        [BsonElement("cancelReason")]
        public string? CancelReason { get; set; }
    }
}
