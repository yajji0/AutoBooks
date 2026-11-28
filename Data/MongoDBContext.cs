using AutoBooks.Models;
using MongoDB.Driver;

namespace AutoBooks.Data
{
    public class MongoDBContext
    {
        private readonly IMongoDatabase _database;

        public MongoDBContext(IMongoDatabase database)
        {
            _database = database;
        }

        public IMongoCollection<ApplicationUser> Users => _database.GetCollection<ApplicationUser>("users");
        public IMongoCollection<Book> Books => _database.GetCollection<Book>("books");
        public IMongoCollection<Branch> Branches => _database.GetCollection<Branch>("branches");
        public IMongoCollection<Inventory> Inventories => _database.GetCollection<Inventory>("inventory");

        public IMongoCollection<Reservation> Reservations => _database.GetCollection<Reservation>("reservations");
        public IMongoCollection<Loan> Loans => _database.GetCollection<Loan>("loans");
        public IMongoCollection<Delivery> Deliveries => _database.GetCollection<Delivery>("deliveries");

        public IMongoCollection<Notification> Notifications => _database.GetCollection<Notification>("notifications");
        public IMongoCollection<AuditLog> AuditLogs => _database.GetCollection<AuditLog>("auditLogs");
        public IMongoCollection<ErrorReports> ErrorReports => _database.GetCollection<ErrorReports>("errorReports");

        public IMongoCollection<LibrarySettings> Settings => _database.GetCollection<LibrarySettings>("settings");
        public IMongoCollection<Counter> Counters => _database.GetCollection<Counter>("counters");
    }
}