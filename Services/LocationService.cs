using AutoBooks.Data;
using AutoBooks.Models;
using MongoDB.Driver;
using System.Globalization;
using System.Text.Json;

namespace AutoBooks.Services
{
    public record GeoPoint(double Latitude, double Longitude);

    public class BranchDistance
    {
        public Branch Branch { get; set; } = new();
        public double DistanceKm { get; set; }
    }

    public class LocationService
    {
        private const double EarthRadiusKm = 6371;
        private readonly MongoDBContext _db;
        private readonly HttpClient _http;
        private readonly ILogger<LocationService> _logger;
        private readonly string _accessToken;

        public LocationService(MongoDBContext db, HttpClient http, IConfiguration configuration, ILogger<LocationService> logger)
        {
            _db = db;
            _http = http;
            _http.BaseAddress = new Uri("https://api.mapbox.com/");
            _logger = logger;
            _accessToken = configuration["Mapbox:AccessToken"] ?? string.Empty;
        }

        public bool IsConfigured => !string.IsNullOrWhiteSpace(_accessToken);

        public async Task<GeoPoint?> GeocodeAsync(string address)
        {
            if (!IsConfigured || string.IsNullOrWhiteSpace(address))
            {
                return null;
            }

            try
            {
                var url = $"search/geocode/v6/forward?q={Uri.EscapeDataString(address)}&limit=1&access_token={_accessToken}";
                using var response = await _http.GetAsync(url);

                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogWarning("Mapbox geocoding failed for {Address}: {Status}", address, (int)response.StatusCode);
                    return null;
                }

                using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

                if (!document.RootElement.TryGetProperty("features", out var features) || features.GetArrayLength() == 0)
                {
                    return null;
                }

                return ReadPoint(features[0]);
            }
            catch (Exception exception) when (exception is HttpRequestException or JsonException or KeyNotFoundException)
            {
                _logger.LogWarning(exception, "Mapbox geocoding errored for {Address}", address);
                return null;
            }
        }

        public async Task<GeoPoint?> GetBranchPointAsync(Branch branch)
        {
            if (TryReadStoredPoint(branch, out var stored))
            {
                return stored;
            }

            return await GeocodeAsync(BuildAddress(branch.Address));
        }

        public async Task<bool> SaveCoordinatesAsync(Branch branch)
        {
            var point = await GetBranchPointAsync(branch);

            if (point is null)
            {
                return false;
            }

            await _db.Branches.UpdateOneAsync(b => b.Id == branch.Id, Builders<Branch>.Update
                .Set(b => b.Location.Type, "Point")
                .Set(b => b.Location.Coordinates, new List<double> { point.Longitude, point.Latitude })
                .Set(b => b.UpdatedAt, DateTime.UtcNow));

            branch.Location.Type = "Point";
            branch.Location.Coordinates = new List<double> { point.Longitude, point.Latitude };

            return true;
        }

        public async Task<int> SyncBranchCoordinatesAsync()
        {
            var branches = await _db.Branches.Find(_ => true).ToListAsync();
            var updated = 0;

            foreach (var branch in branches.Where(b => !TryReadStoredPoint(b, out _)))
            {
                if (await SaveCoordinatesAsync(branch))
                {
                    updated++;
                }
            }

            return updated;
        }

        public async Task<List<BranchDistance>> NearestBranchesAsync(GeoPoint origin, int take = 5)
        {
            var branches = await _db.Branches.Find(_ => true).ToListAsync();

            return branches
                .Where(IsOpenForVisits)
                .Select(branch => TryReadStoredPoint(branch, out var point)
                    ? new BranchDistance { Branch = branch, DistanceKm = DistanceKm(origin, point) }
                    : null)
                .Where(distance => distance is not null)
                .Select(distance => distance!)
                .OrderBy(distance => distance.DistanceKm)
                .Take(take)
                .ToList();
        }

        public string StaticMapUrl(GeoPoint point, int width = 640, int height = 320)
        {
            if (!IsConfigured)
            {
                return string.Empty;
            }

            var latitude = point.Latitude.ToString("0.######", CultureInfo.InvariantCulture);
            var longitude = point.Longitude.ToString("0.######", CultureInfo.InvariantCulture);
            var pin = $"pin-s+0f766e({longitude},{latitude})";

            return $"https://api.mapbox.com/styles/v1/mapbox/streets-v12/static/{pin}/{longitude},{latitude},13,0/{width}x{height}@2x?access_token={_accessToken}";
        }

        public static double DistanceKm(GeoPoint from, GeoPoint to)
        {
            var latitudeDelta = ToRadians(to.Latitude - from.Latitude);
            var longitudeDelta = ToRadians(to.Longitude - from.Longitude);

            var halfChord = Math.Sin(latitudeDelta / 2) * Math.Sin(latitudeDelta / 2)
                + Math.Cos(ToRadians(from.Latitude)) * Math.Cos(ToRadians(to.Latitude))
                * Math.Sin(longitudeDelta / 2) * Math.Sin(longitudeDelta / 2);

            return EarthRadiusKm * 2 * Math.Atan2(Math.Sqrt(halfChord), Math.Sqrt(1 - halfChord));
        }

        private static bool TryReadStoredPoint(Branch branch, out GeoPoint point)
        {
            point = new GeoPoint(0, 0);

            if (branch.Location.Coordinates.Count < 2)
            {
                return false;
            }

            point = new GeoPoint(branch.Location.Coordinates[1], branch.Location.Coordinates[0]);

            return true;
        }

        private static GeoPoint ReadPoint(JsonElement feature)
        {
            var coordinates = feature.GetProperty("geometry").GetProperty("coordinates");

            return new GeoPoint(coordinates[1].GetDouble(), coordinates[0].GetDouble());
        }

        private static bool IsOpenForVisits(Branch branch)
        {
            return !string.Equals(branch.Status, "inactive", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(branch.Status, "closed", StringComparison.OrdinalIgnoreCase);
        }

        private static string BuildAddress(BranchAddress address)
        {
            return string.Join(", ", new[] { address.Street, address.District, address.City, address.Region, address.PostalCode }
                .Where(part => !string.IsNullOrWhiteSpace(part)));
        }

        private static double ToRadians(double degrees) => degrees * Math.PI / 180;
    }
}
