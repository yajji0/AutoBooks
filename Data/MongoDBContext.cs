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

        public IMongoCollection<StaffUser> Users => _database.GetCollection<StaffUser>("users");
        public IMongoCollection<Book> Books => _database.GetCollection<Book>("books");
        public IMongoCollection<Inventory> Inventories => _database.GetCollection<Inventory>("inventory");
        public IMongoCollection<Borrower> Borrowers => _database.GetCollection<Borrower>("borrowers");
        public IMongoCollection<Loan> Loans => _database.GetCollection<Loan>("loans");
        public IMongoCollection<Donation> Donations => _database.GetCollection<Donation>("donations");
        public IMongoCollection<AuditLog> AuditLogs => _database.GetCollection<AuditLog>("auditLogs");
        public IMongoCollection<ErrorReports> ErrorReports => _database.GetCollection<ErrorReports>("errorReports");
        public IMongoCollection<LibrarySettings> Settings => _database.GetCollection<LibrarySettings>("settings");
        public IMongoCollection<Counter> Counters => _database.GetCollection<Counter>("counters");
    }
}
