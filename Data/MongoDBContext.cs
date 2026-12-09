using AutoBooks.Models;
using AutoBooks.Services;
using MongoDB.Bson;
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
        public IMongoCollection<AuditLog> AuditLogs => _database.GetCollection<AuditLog>("auditLogs");
        public IMongoCollection<ErrorReports> ErrorReports => _database.GetCollection<ErrorReports>("errorReports");
        public IMongoCollection<LibrarySettings> Settings => _database.GetCollection<LibrarySettings>("settings");
        public IMongoCollection<MongoDataProtectionRepository.KeyDoc> DataProtectionKeys => _database.GetCollection<MongoDataProtectionRepository.KeyDoc>("dataProtectionKeys");
        public IMongoCollection<BsonDocument> AppState => _database.GetCollection<BsonDocument>("appState");
    }
}
