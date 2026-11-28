using MongoDB.Bson.Serialization.Attributes;

namespace AutoBooks.Models
{
    public class LibrarySettings
    {
        [BsonId]
        public string Id { get; set; } = "library_policy";

        [BsonElement("loanPeriodDays")]
        public int LoanPeriodDays { get; set; }

        [BsonElement("maxRenewals")]
        public int MaxRenewals { get; set; }

        [BsonElement("reservationHoldHours")]
        public int ReservationHoldHours { get; set; }

        [BsonElement("overdueGraceDays")]
        public int OverdueGraceDays { get; set; }

        [BsonElement("maxActiveLoans")]
        public int MaxActiveLoans { get; set; }

        [BsonElement("inactivityDeactivationDays")]
        public int InactivityDeactivationDays { get; set; }

        [BsonElement("finePerDayPhp")]
        public decimal FinePerDayPhp { get; set; }

        [BsonElement("currency")]
        public string Currency { get; set; } = "PHP";

        [BsonElement("updatedAt")]
        public DateTime UpdatedAt { get; set; }
    }
}