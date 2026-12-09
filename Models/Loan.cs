using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace AutoBooks.Models
{
    public class Loan
    {
        [BsonId]
        public ObjectId Id { get; set; }

        [BsonElement("borrowerId")]
        public ObjectId BorrowerId { get; set; }

        [BsonElement("inventoryId")]
        public ObjectId InventoryId { get; set; }

        [BsonElement("bookId")]
        public ObjectId BookId { get; set; }

        // Kept on the loan so history still shows the title after the book is deleted.
        [BsonElement("bookTitle")]
        public string BookTitle { get; set; } = string.Empty;

        [BsonElement("checkedOutAt")]
        public DateTime CheckedOutAt { get; set; }

        [BsonElement("dueAt")]
        public DateTime DueAt { get; set; }

        [BsonElement("returnedAt")]
        public DateTime? ReturnedAt { get; set; }

        [BsonElement("status")]
        public string Status { get; set; } = "Active";

        [BsonElement("fineAmount")]
        public decimal? FineAmount { get; set; }

        [BsonElement("checkedOutByStaff")]
        public string CheckedOutByStaff { get; set; } = string.Empty;

        [BsonElement("returnedByStaff")]
        public string ReturnedByStaff { get; set; } = string.Empty;
    }
}
