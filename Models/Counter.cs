using MongoDB.Bson.Serialization.Attributes;

namespace AutoBooks.Models
{
    public class Counter
    {
        [BsonId]
        public string Id { get; set; } = string.Empty;

        [BsonElement("seq")]
        public int Seq { get; set; }
    }
}