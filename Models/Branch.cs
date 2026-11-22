using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace AutoBooks.Models
{
    public class Branch
    {
        [BsonId]
        public ObjectId Id { get; set; } 

        [BsonElement("name")]
        public string Name { get; set; } = string.Empty;

        [BsonElement("address")]
        public BranchAddress Address { get; set; } = new();

        [BsonElement("code")]
        public string Code { get; set; } = string.Empty;

        [BsonElement("contact")]
        public BranchContact Contact { get; set; } = new();

        [BsonElement("location")]
        public Location Location { get; set; } = new();

        [BsonElement("operatingHours")]
        public List<OperatingHours> OperatingHours { get; set; } = new();   

        [BsonElement("status")]
        public string Status { get; set; } = string.Empty;

        [BsonElement("createdAt")]
        public DateTime CreatedAt { get; set; }

        [BsonElement("updatedAt")]
        public DateTime UpdatedAt { get; set; }


    }

    public class BranchAddress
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

    public class BranchContact
    {
        [BsonElement("phone")]
        public string Phone { get; set; } = string.Empty;

        [BsonElement("email")]
        public string Email { get; set; } = string.Empty;
    }


    public class Location
    {
        [BsonElement("type")]
        public string Type { get; set; } = "Point";

        [BsonElement("coordinates")]
        public List<double> Coordinates { get; set; } = new();
    }

    public class OperatingHours
    {
        [BsonElement("day")]
        public string Day { get; set; } = string.Empty;

        [BsonElement ("open")]
        public string? Open { get; set; } 

        [BsonElement("close")]
        public string? Close { get; set; }

        [BsonElement("closed")]
        public bool Closed { get; set; }

    }
}


    