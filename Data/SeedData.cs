using AutoBooks.Models;
using AutoBooks.Services;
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

        // Seeds about 10 clearly-marked sample audit entries, only when the log is empty.
        public static async Task EnsureAuditSeededAsync(MongoDBContext db)
        {
            var existing = await db.AuditLogs.CountDocumentsAsync(FilterDefinition<AuditLog>.Empty);

            if (existing > 0)
            {
                return;
            }

            var staff = await db.Users.Find(FilterDefinition<StaffUser>.Empty).ToListAsync();

            if (staff.Count == 0)
            {
                return;
            }

            var books = await db.Books.Find(FilterDefinition<Book>.Empty).Limit(2).ToListAsync();
            var borrower = await db.Borrowers.Find(FilterDefinition<Borrower>.Empty).FirstOrDefaultAsync();

            var now = DateTime.UtcNow;

            string Actor(int index) => staff[index % staff.Count].FullName;
            string Title(int index) => books.Count == 0 ? "a book" : books[index % books.Count].Title;
            string BorrowerText() => borrower?.FullName ?? "a borrower";

            var entries = new List<AuditLog>
            {
                new() { ActorName = Actor(0), Action = AuditActions.Login, EntityType = AuditEntities.User, Details = "Signed in from the staff login page (sample)", CreatedAt = now.AddHours(-2) },
                new() { ActorName = Actor(1), Action = AuditActions.Add, EntityType = AuditEntities.Book, Details = $"3 copies of \"{Title(0)}\" added (sample)", CreatedAt = now.AddDays(-1).AddHours(-3) },
                new() { ActorName = Actor(0), Action = AuditActions.Update, EntityType = AuditEntities.Inventory, Details = $"\"{Title(1)}\" stock set to 4 (sample)", CreatedAt = now.AddDays(-2).AddHours(-6) },
                new() { ActorName = Actor(1), Action = AuditActions.Checkout, EntityType = AuditEntities.Loan, Details = $"\"{Title(0)}\" -> {BorrowerText()} (sample)", CreatedAt = now.AddDays(-2).AddHours(-19) },
                new() { ActorName = Actor(0), Action = AuditActions.Return, EntityType = AuditEntities.Loan, Details = $"\"{Title(1)}\" returned (sample)", CreatedAt = now.AddDays(-3).AddHours(-4) },
                new() { ActorName = Actor(1), Action = AuditActions.UpdateStatus, EntityType = AuditEntities.Borrower, EntityId = borrower?.Id, Details = $"{BorrowerText()}: marked blocked (sample)", CreatedAt = now.AddDays(-4).AddHours(-2) },
                new() { ActorName = Actor(0), Action = AuditActions.Update, EntityType = AuditEntities.Settings, Details = "Loan period set to 14 days (sample)", CreatedAt = now.AddDays(-4).AddHours(-21) },
                new() { ActorName = Actor(0), Action = AuditActions.CreateStaff, EntityType = AuditEntities.User, Details = "Created librarian3@autobooks.ph as librarian (sample)", CreatedAt = now.AddDays(-5).AddHours(-5) },
                new() { ActorName = Actor(1), Action = AuditActions.Login, EntityType = AuditEntities.User, Details = "Signed in from the staff login page (sample)", CreatedAt = now.AddDays(-6).AddHours(-2) },
                new() { ActorName = Actor(0), Action = AuditActions.Return, EntityType = AuditEntities.Loan, Details = $"\"{Title(0)}\" returned (sample)", CreatedAt = now.AddDays(-6).AddHours(-18) }
            };

            await db.AuditLogs.InsertManyAsync(entries);
        }
    }
}
