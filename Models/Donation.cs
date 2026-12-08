using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace AutoBooks.Models
{
    public class Donation
    {
        [BsonId]
        public ObjectId Id { get; set; }

        [BsonElement("donorName")]
        public string DonorName { get; set; } = string.Empty;

        [BsonElement("receivedAt")]
        public DateTime ReceivedAt { get; set; }

        [BsonElement("receivedBy")]
        public string ReceivedBy { get; set; } = string.Empty;

        [BsonElement("notes")]
        public string? Notes { get; set; }

        [BsonElement("items")]
        public List<DonationItem> Items { get; set; } = new();

        [BsonElement("createdAt")]
        public DateTime CreatedAt { get; set; }
    }

    public class DonationItem
    {
        [BsonElement("bookId")]
        public ObjectId BookId { get; set; }

        [BsonElement("quantity")]
        public int Quantity { get; set; }
    }
}
