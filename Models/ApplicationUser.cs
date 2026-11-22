using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace AutoBooks.Models
{
    public class ApplicationUser
    {
        [BsonId]
        public ObjectId Id { get; set; } 

        [BsonElement("fullName")]
        public string FullName { get; set; } = string.Empty;

        [BsonElement("email")]
        public string Email { get; set; } = string.Empty;

        [BsonElement("passwordHash")]
        public string PasswordHash { get; set; } = string.Empty;

        [BsonElement("role")]
        public string Role { get; set; } = string.Empty;

        [BsonElement("status")]
        public string Status { get; set; } = string.Empty;

        [BsonElement("homeBranchId")]
        public ObjectId HomeBranchId { get; set; }

        [BsonElement("phone")]   
        public string PhoneNumber { get; set; } = string.Empty;

        [BsonElement("address")]
        public UserAddress Address { get; set; } = new();

        [BsonElement("stats")]
        public Stats Stats { get; set; } = new();

        [BsonElement("lastLoginAt")]
        public DateTime LastLoginAt { get; set; }

        [BsonElement("lastActiveAt")]
        public DateTime LastActiveAt { get; set; }

        [BsonElement("deactivatedAt")]
        public DateTime? DeactivatedAt { get; set; }

        [BsonElement("reactivatedAt")]
        public DateTime? ReactivatedAt { get; set; }

        [BsonElement("createdAt")]
        public DateTime CreatedAt { get; set; }

        [BsonElement("updatedAt")]
        public DateTime UpdatedAt { get; set; }

    }

    public class  UserAddress
    {
        [BsonElement("street")]
        public string Street { get; set; } = string.Empty;

        [BsonElement("district")]
        public string District { get; set; } = string.Empty;

        [BsonElement("city")]
        public string City { get; set; } = string.Empty;

        [BsonElement("region")]
        public string Region { get; set; } = string.Empty;

        [BsonElement("postalCode")]
        public string PostalCode { get; set; } = string.Empty;
    }

    public class Stats
    {
        [BsonElement("activeLoans")]
        public int ActiveLoans { get; set; }

        [BsonElement("overdueLoans")]
        public int OverdueLoans { get; set; }

        [BsonElement("completedLoans")]
        public int CompletedLoans { get; set; }
    }

}
