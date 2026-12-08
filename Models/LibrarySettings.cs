using MongoDB.Bson.Serialization.Attributes;

namespace AutoBooks.Models
{
    public class LibrarySettings
    {
        [BsonId]
        public string Id { get; set; } = "library_policy";

        [BsonElement("libraryName")]
        public string LibraryName { get; set; } = string.Empty;

        [BsonElement("address")]
        public string Address { get; set; } = string.Empty;

        [BsonElement("contactEmail")]
        public string ContactEmail { get; set; } = string.Empty;

        [BsonElement("contactPhone")]
        public string ContactPhone { get; set; } = string.Empty;

        [BsonElement("opacEnabled")]
        public bool OpacEnabled { get; set; } = true;

        [BsonElement("loanPeriodDays")]
        public int LoanPeriodDays { get; set; }

        [BsonElement("maxRenewals")]
        public int MaxRenewals { get; set; }

        [BsonElement("overdueGraceDays")]
        public int OverdueGraceDays { get; set; }

        [BsonElement("maxActiveLoans")]
        public int MaxActiveLoans { get; set; }

        [BsonElement("finePerDayPhp")]
        public decimal FinePerDayPhp { get; set; }

        [BsonElement("currency")]
        public string Currency { get; set; } = "PHP";

        [BsonElement("updatedAt")]
        public DateTime UpdatedAt { get; set; }
    }
}
