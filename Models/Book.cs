using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace AutoBooks.Models
{
    public class Book
    {
        [BsonId]
        public ObjectId Id { get; set; } 

        [BsonElement("authors")]
        public List <string> Authors { get; set; } = new();

        [BsonElement("categories")]
        public List <string> Categories { get; set; } = new();

        [BsonElement("coverUrl")]
        public string CoverUrl { get; set; } = string.Empty;

        [BsonElement("description")]
        public string Description { get; set; } = string.Empty;

        [BsonElement("genre")]
        public string Genre { get; set; } = string.Empty;

        [BsonElement("isbn10")]
        public string Isbn10 { get; set; } = string.Empty;

        [BsonElement("isbn13")]
        public string Isbn13 { get; set; } = string.Empty;

        [BsonElement("language")]
        public string Language { get; set; } = string.Empty;

        [BsonElement("pageCount")]
        public int PageCount { get; set; }

        [BsonElement("publishedYear")]
        public int PublishedYear { get; set; }

        [BsonElement("publisher")]
        public string Publisher { get; set; } = string.Empty;

        [BsonElement("subtitle")]
        public string? Subtitle { get; set; }

        [BsonElement("title")]
        public string Title { get; set; } = string.Empty;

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
