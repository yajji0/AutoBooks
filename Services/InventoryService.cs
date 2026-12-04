using AutoBooks.Data;
using AutoBooks.Models;
using MongoDB.Bson;
using MongoDB.Driver;

namespace AutoBooks.Services
{
    public class InventoryService
    {
        private readonly MongoDBContext _db;
        private readonly ILogger<InventoryService> _logger;

        public InventoryService(MongoDBContext db, ILogger<InventoryService> logger)
        {
            _db = db;
            _logger = logger;
        }

        public async Task<Inventory?> GetAsync(ObjectId inventoryId)
        {
            return await _db.Inventories.Find(i => i.Id == inventoryId).FirstOrDefaultAsync();
        }

        public async Task<Inventory?> GetAsync(ObjectId bookId, ObjectId branchId)
        {
            return await _db.Inventories
                .Find(i => i.BookId == bookId && i.BranchId == branchId)
                .FirstOrDefaultAsync();
        }

        public async Task<List<Inventory>> ForBranchAsync(ObjectId branchId)
        {
            return await _db.Inventories.Find(i => i.BranchId == branchId).ToListAsync();
        }

        public async Task<int> AddCopiesAsync(ObjectId bookId, ObjectId branchId, int copies, string shelfLocation)
        {
            if (copies < 1)
            {
                return 0;
            }

            var now = DateTime.UtcNow;
            var inventory = await GetAsync(bookId, branchId);

            if (inventory is null)
            {
                await _db.Inventories.InsertOneAsync(new Inventory
                {
                    BookId = bookId,
                    BranchId = branchId,
                    TotalCopies = copies,
                    AvailableCount = copies,
                    ShelfLocation = shelfLocation.Trim(),
                    CreatedAt = now,
                    UpdatedAt = now,
                    LastRestockedAt = now
                });

                return copies;
            }

            var update = Builders<Inventory>.Update
                .Inc(i => i.TotalCopies, copies)
                .Inc(i => i.AvailableCount, copies)
                .Set(i => i.LastRestockedAt, now)
                .Set(i => i.UpdatedAt, now);

            if (!string.IsNullOrWhiteSpace(shelfLocation))
            {
                update = update.Set(i => i.ShelfLocation, shelfLocation.Trim());
            }

            await _db.Inventories.UpdateOneAsync(i => i.Id == inventory.Id, update);

            return copies;
        }

        public async Task<bool> SetTotalCopiesAsync(ObjectId inventoryId, int totalCopies, string shelfLocation, int reorderThreshold)
        {
            var inventory = await GetAsync(inventoryId);

            if (inventory is null || totalCopies < 0)
            {
                return false;
            }

            var held = inventory.TotalCopies - inventory.AvailableCount;

            if (totalCopies < held)
            {
                _logger.LogWarning(
                    "Inventory {InventoryId} holds {Held} copies, cannot shrink to {TotalCopies}.",
                    inventoryId,
                    held,
                    totalCopies);

                return false;
            }

            var difference = totalCopies - inventory.TotalCopies;

            await _db.Inventories.UpdateOneAsync(i => i.Id == inventoryId, Builders<Inventory>.Update
                .Set(i => i.TotalCopies, totalCopies)
                .Inc(i => i.AvailableCount, difference)
                .Set(i => i.ShelfLocation, shelfLocation.Trim())
                .Set(i => i.ReorderThreshold, reorderThreshold)
                .Set(i => i.UpdatedAt, DateTime.UtcNow));

            return true;
        }

        public async Task<bool> ReserveAsync(ObjectId inventoryId)
        {
            var result = await _db.Inventories.UpdateOneAsync(
                i => i.Id == inventoryId && i.AvailableCount > 0,
                Builders<Inventory>.Update
                    .Inc(i => i.AvailableCount, -1)
                    .Inc(i => i.ReservedCount, 1)
                    .Set(i => i.UpdatedAt, DateTime.UtcNow));

            return result.ModifiedCount > 0;
        }

        public async Task<bool> ReleaseReservationAsync(ObjectId inventoryId)
        {
            var result = await _db.Inventories.UpdateOneAsync(
                i => i.Id == inventoryId && i.ReservedCount > 0,
                Builders<Inventory>.Update
                    .Inc(i => i.ReservedCount, -1)
                    .Inc(i => i.AvailableCount, 1)
                    .Set(i => i.UpdatedAt, DateTime.UtcNow));

            return result.ModifiedCount > 0;
        }

        public async Task<bool> CheckOutAsync(ObjectId inventoryId, bool fromReservation)
        {
            var filter = fromReservation
                ? Builders<Inventory>.Filter.Where(i => i.Id == inventoryId && i.ReservedCount > 0)
                : Builders<Inventory>.Filter.Where(i => i.Id == inventoryId && i.AvailableCount > 0);

            var update = fromReservation
                ? Builders<Inventory>.Update
                    .Inc(i => i.ReservedCount, -1)
                    .Inc(i => i.OnLoanCount, 1)
                    .Set(i => i.UpdatedAt, DateTime.UtcNow)
                : Builders<Inventory>.Update
                    .Inc(i => i.AvailableCount, -1)
                    .Inc(i => i.OnLoanCount, 1)
                    .Set(i => i.UpdatedAt, DateTime.UtcNow);

            var result = await _db.Inventories.UpdateOneAsync(filter, update);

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

        public async Task<List<Inventory>> LowStockAsync(ObjectId branchId, int take = 20)
        {
            var inventory = await ForBranchAsync(branchId);

            return inventory
                .Where(i => i.TotalCopies > 0 && i.AvailableCount <= i.ReorderThreshold)
                .OrderBy(i => i.AvailableCount)
                .Take(take)
                .ToList();
        }
    }
}
