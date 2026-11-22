using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;
namespace AutoBooks.Models
{
    public class Delivery
    {
        [BsonId]
        public ObjectId Id { get; set; }
        [BsonElement("branchId")]
        public ObjectId BranchId { get; set; }
        [BsonElement("receivedByUserId")]
        public ObjectId ReceivedByUserId { get; set; }
        [BsonElement("deliveryReference")]
        public string DeliveryReference { get; set; } = string.Empty;
        [BsonElement("source")]
        public string Source { get; set; } = "delivery";
        [BsonElement("status")]
        public string Status { get; set; } = "received";
        [BsonElement("items")]
        public List<DeliveryItem> Items { get; set; } = new();
        [BsonElement("notes")]
        public string? Notes { get; set; }
        [BsonElement("receivedAt")]
        public DateTime ReceivedAt { get; set; }
        [BsonElement("createdAt")]
        public DateTime CreatedAt { get; set; }
    }
    public class DeliveryItem
    {
        [BsonElement("bookId")]
        public ObjectId BookId { get; set; }
        [BsonElement("quantity")]
        public int Quantity { get; set; }
        [BsonElement("shelfLocation")]
        public string ShelfLocation { get; set; } = string.Empty;
    }
}