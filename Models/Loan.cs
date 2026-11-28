using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace AutoBooks.Models
{
    public class Loan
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

        [BsonElement("reservationId")]
        public ObjectId? ReservationId { get; set; }

        [BsonElement("checkedOutByUserId")]
        public ObjectId CheckedOutByUserId { get; set; }

        [BsonElement("checkedOutAt")]
        public DateTime CheckedOutAt { get; set; }

        [BsonElement("dueAt")]
        public DateTime DueAt { get; set; }

        [BsonElement("returnedAt")]
        public DateTime? ReturnedAt { get; set; }

        [BsonElement("returnedByUserId")]
        public ObjectId? ReturnedByUserId { get; set; }

        [BsonElement("status")]
        public string Status { get; set; } = "active";

        [BsonElement("renewalCount")]
        public int RenewalCount { get; set; }

        [BsonElement("fineAmount")]
        public decimal? FineAmount { get; set; }
    }
}