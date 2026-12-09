using AutoBooks.Data;
using AutoBooks.Models;
using MongoDB.Bson;
using MongoDB.Driver;

namespace AutoBooks.Services
{
    public class InventoryService
    {
        private readonly MongoDBContext _db;

        public InventoryService(MongoDBContext db)
        {
            _db = db;
        }

        public async Task<List<Inventory>> AllAsync()
        {
            return await _db.Inventories.Find(_ => true).ToListAsync();
        }

        public async Task<Inventory?> GetByBookAsync(ObjectId bookId)
        {
            return await _db.Inventories.Find(i => i.BookId == bookId).FirstOrDefaultAsync();
        }

        public async Task AddCopiesAsync(ObjectId bookId, int copies, string shelfLocation)
        {
            if (copies < 1)
            {
                return;
            }

            var now = DateTime.UtcNow;
            var inventory = await GetByBookAsync(bookId);
            var shelf = (shelfLocation ?? string.Empty).Trim();

            if (inventory is null)
            {
                await _db.Inventories.InsertOneAsync(new Inventory
                {
                    BookId = bookId,
                    TotalCopies = copies,
                    AvailableCount = copies,
                    ShelfLocation = shelf,
                    CreatedAt = now,
                    UpdatedAt = now,
                    LastRestockedAt = now
                });

                return;
            }

            var update = Builders<Inventory>.Update
                .Inc(i => i.TotalCopies, copies)
                .Inc(i => i.AvailableCount, copies)
                .Set(i => i.LastRestockedAt, now)
                .Set(i => i.UpdatedAt, now);

            if (!string.IsNullOrEmpty(shelf))
            {
                update = update.Set(i => i.ShelfLocation, shelf);
            }

            await _db.Inventories.UpdateOneAsync(i => i.Id == inventory.Id, update);
        }

        public async Task<bool> SetTotalCopiesAsync(ObjectId inventoryId, int totalCopies, int minimumStockLevel, string shelfLocation)
        {
            var inventory = await _db.Inventories.Find(i => i.Id == inventoryId).FirstOrDefaultAsync();

            if (inventory is null || totalCopies < 0 || totalCopies < inventory.OnLoanCount || minimumStockLevel < 0)
            {
                return false;
            }

            var difference = totalCopies - inventory.TotalCopies;

            await _db.Inventories.UpdateOneAsync(i => i.Id == inventoryId, Builders<Inventory>.Update
                .Set(i => i.TotalCopies, totalCopies)
                .Inc(i => i.AvailableCount, difference)
                .Set(i => i.MinimumStockLevel, minimumStockLevel)
                .Set(i => i.ShelfLocation, (shelfLocation ?? string.Empty).Trim())
                .Set(i => i.UpdatedAt, DateTime.UtcNow));

            return true;
        }

        public async Task<bool> CheckOutAsync(ObjectId inventoryId)
        {
            var result = await _db.Inventories.UpdateOneAsync(
                i => i.Id == inventoryId && i.AvailableCount > 0,
                Builders<Inventory>.Update
                    .Inc(i => i.AvailableCount, -1)
                    .Inc(i => i.OnLoanCount, 1)
                    .Set(i => i.UpdatedAt, DateTime.UtcNow));

            return result.ModifiedCount > 0;
        }

        public async Task<bool> ReturnAsync(ObjectId inventoryId)
        {
            var result = await _db.Inventories.UpdateOneAsync(
                i => i.Id == inventoryId && i.OnLoanCount > 0,
                Builders<Inventory>.Update
                    .Inc(i => i.OnLoanCount, -1)
                    .Inc(i => i.AvailableCount, 1)
                    .Set(i => i.UpdatedAt, DateTime.UtcNow));

            return result.ModifiedCount > 0;
        }
    }
}
