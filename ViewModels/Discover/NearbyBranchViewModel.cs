using MongoDB.Bson;

namespace AutoBooks.ViewModels.Discover
{
    public class NearbyBranchViewModel
    {
        public ObjectId BranchId { get; set; }
        public string BranchName { get; set; } = string.Empty;
        public string Code { get; set; } = string.Empty;
        public string Address { get; set; } = string.Empty;
        public string Phone { get; set; } = string.Empty;
        public double DistanceKm { get; set; }
        public double Latitude { get; set; }
        public double Longitude { get; set; }
        public bool IsOpenNow { get; set; }
        public string TodayHours { get; set; } = string.Empty;
        public List<BookCardViewModel> AvailableBooks { get; set; } = new();
    }
}
