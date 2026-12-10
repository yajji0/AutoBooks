using MongoDB.Bson.Serialization.Attributes;

namespace AutoBooks.Models
{
    // One-time form token. The TTL index removes the document after ExpiresAt.
    public class FormToken
    {
        [BsonId]
        public string Id { get; set; } = string.Empty;

        [BsonElement("expiresAt")]
        public DateTime ExpiresAt { get; set; }
    }
}
