using AutoBooks.Models;
using MongoDB.Driver;

namespace AutoBooks.Data
{
    public static class SeedData
    {
        // Only seeds when the catalogue is completely empty.
        public static async Task EnsureSeededAsync(MongoDBContext db)
        {
            var bookCount = await db.Books.CountDocumentsAsync(FilterDefinition<Book>.Empty);
            var inventoryCount = await db.Inventories.CountDocumentsAsync(FilterDefinition<Inventory>.Empty);

            if (bookCount > 0 || inventoryCount > 0)
            {
                return;
            }

            var now = DateTime.UtcNow;

            var books = new List<Book>
            {
                new() { Title = "The Hobbit", Authors = new List<string> { "J.R.R. Tolkien" }, Isbn13 = "9780547928227", Genre = "Fantasy", Language = "English", PublishedYear = 1937, PageCount = 310, CreatedAt = now, UpdatedAt = now },
                new() { Title = "Clean Code", Authors = new List<string> { "Robert C. Martin" }, Isbn13 = "9780132350884", Genre = "Programming", Language = "English", PublishedYear = 2008, PageCount = 464, CreatedAt = now, UpdatedAt = now },
                new() { Title = "Sapiens", Authors = new List<string> { "Yuval Noah Harari" }, Isbn13 = "9780062316097", Genre = "History", Language = "English", PublishedYear = 2011, PageCount = 464, CreatedAt = now, UpdatedAt = now },
                new() { Title = "Norwegian Wood", Authors = new List<string> { "Haruki Murakami" }, Isbn13 = "9780375704024", Genre = "Fiction", Language = "English", PublishedYear = 1987, PageCount = 296, CreatedAt = now, UpdatedAt = now },
                new() { Title = "Thinking, Fast and Slow", Authors = new List<string> { "Daniel Kahneman" }, Isbn13 = "9780374533557", Genre = "Psychology", Language = "English", PublishedYear = 2011, PageCount = 499, CreatedAt = now, UpdatedAt = now }
            };

            await db.Books.InsertManyAsync(books);

            // 11 copies across the 5 titles.
            var copies = new[] { 3, 2, 3, 2, 1 };
            var shelves = new[] { "FIC-01-A", "NF-02-B", "HIS-03-C", "FIC-01-B", "PSY-04-A" };
            var inventories = new List<Inventory>();

            for (var i = 0; i < books.Count; i++)
            {
                inventories.Add(new Inventory
                {
                    BookId = books[i].Id,
                    TotalCopies = copies[i],
                    AvailableCount = copies[i],
                    OnLoanCount = 0,
                    ShelfLocation = shelves[i],
                    MinimumStockLevel = 2,
                    CreatedAt = now,
                    UpdatedAt = now,
                    LastRestockedAt = now
                });
            }

            await db.Inventories.InsertManyAsync(inventories);
        }
    }
}
