using AutoBooks.Data;
using AutoBooks.Models;
using AutoBooks.ViewModels.Account;
using AutoBooks.ViewModels.Admin;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Bson;
using MongoDB.Driver;
using System.Text.RegularExpressions;

namespace AutoBooks.Controllers.Admin
{
    public class InventoryController : AdminControllerBase
    {
        public InventoryController(MongoDBContext db) : base(db)
        {
        }

        [HttpGet]
        public async Task<IActionResult> Index(string? search, string? status, int page = 1)
        {
            var branch = await CurrentBranchAsync();

            var model = new InventoryListViewModel
            {
                Search = search?.Trim() ?? string.Empty,
                StatusFilter = status ?? string.Empty,
                BranchId = branch?.Id,
                BranchName = branch?.Name ?? string.Empty,
                Page = page < 1 ? 1 : page
            };

            if (branch is null)
            {
                return View(model);
            }

            var inventory = await Db.Inventories.Find(i => i.BranchId == branch.Id).ToListAsync();
            var bookIds = inventory.Select(i => i.BookId).Distinct().ToList();
            var books = await Db.Books.Find(Builders<Book>.Filter.In(b => b.Id, bookIds)).ToListAsync();
            var bookLookup = books.ToDictionary(b => b.Id);

            var rows = inventory
                .Where(i => bookLookup.ContainsKey(i.BookId))
                .Select(i =>
                {
                    var book = bookLookup[i.BookId];

                    return new InventoryRowViewModel
                    {
                        BookId = book.Id,
                        Title = book.Title,
                        Authors = book.Authors,
                        Isbn13 = book.Isbn13,
                        Genre = book.Genre,
                        ShelfLocation = i.ShelfLocation,
                        AvailableCount = i.AvailableCount,
                        ReservedCount = i.ReservedCount,
                        TotalCopies = i.TotalCopies
                    };
                })
                .ToList();

            if (!string.IsNullOrEmpty(model.Search))
            {
                var pattern = new Regex(Regex.Escape(model.Search), RegexOptions.IgnoreCase);

                rows = rows
                    .Where(r => pattern.IsMatch(r.Title) || pattern.IsMatch(r.Isbn13) || r.Authors.Any(a => pattern.IsMatch(a)))
                    .ToList();
            }

            if (!string.IsNullOrEmpty(model.StatusFilter))
            {
                rows = rows.Where(r => string.Equals(r.Status, model.StatusFilter, StringComparison.OrdinalIgnoreCase)).ToList();
            }

            model.TotalCount = rows.Count;
            model.Rows = rows
                .OrderBy(r => r.Title)
                .Skip((model.Page - 1) * model.PageSize)
                .Take(model.PageSize)
                .ToList();

            return View(model);
        }

        [HttpGet]
        public async Task<IActionResult> Add()
        {
            var branch = await CurrentBranchAsync();

            var model = new AddBooksViewModel { BranchId = branch?.Id };

            await FillBranchesAsync(model);

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Add(AddBooksViewModel model)
        {
            await FillBranchesAsync(model);

            if (model.BulkMode)
            {
                ModelState.AddModelError(string.Empty, "Bulk import needs a prepared dataset file, which is not available yet.");
            }

            if (string.IsNullOrWhiteSpace(model.Title))
            {
                ModelState.AddModelError(nameof(model.Title), "A title is required.");
            }

            if (model.CopiesReceived < 1)
            {
                ModelState.AddModelError(nameof(model.CopiesReceived), "Enter at least one copy.");
            }

            if (model.BranchId is null)
            {
                ModelState.AddModelError(nameof(model.BranchId), "Choose a branch.");
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var now = DateTime.UtcNow;
            var isbn = model.Isbn.Trim();

            var book = string.IsNullOrEmpty(isbn)
                ? null
                : await Db.Books.Find(b => b.Isbn13 == isbn).FirstOrDefaultAsync();

            if (book is null)
            {
                book = new Book
                {
                    Title = model.Title.Trim(),
                    Isbn13 = isbn,
                    Authors = model.Authors.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList(),
                    Categories = model.Category.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList(),
                    Genre = model.Genre.Trim(),
                    Language = model.Language.Trim(),
                    PublishedYear = model.PublishedYear,
                    PageCount = model.PageCount,
                    CreatedAt = now,
                    UpdatedAt = now
                };

                await Db.Books.InsertOneAsync(book);
            }

            var branchId = model.BranchId!.Value;

            var inventory = await Db.Inventories
                .Find(i => i.BookId == book.Id && i.BranchId == branchId)
                .FirstOrDefaultAsync();

            if (inventory is null)
            {
                await Db.Inventories.InsertOneAsync(new Inventory
                {
                    BookId = book.Id,
                    BranchId = branchId,
                    TotalCopies = model.CopiesReceived,
                    AvailableCount = model.CopiesReceived,
                    ShelfLocation = model.ShelfLocation.Trim(),
                    CreatedAt = now,
                    UpdatedAt = now,
                    LastRestockedAt = now
                });
            }
            else
            {
                await Db.Inventories.UpdateOneAsync(i => i.Id == inventory.Id, Builders<Inventory>.Update
                    .Inc(i => i.TotalCopies, model.CopiesReceived)
                    .Inc(i => i.AvailableCount, model.CopiesReceived)
                    .Set(i => i.ShelfLocation, model.ShelfLocation.Trim())
                    .Set(i => i.LastRestockedAt, now)
                    .Set(i => i.UpdatedAt, now));
            }

            TempData["InventoryMessage"] = $"{model.CopiesReceived} copies added.";

            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        public async Task<IActionResult> Edit(string id)
        {
            if (!ObjectId.TryParse(id, out var inventoryId))
            {
                return NotFound();
            }

            var inventory = await Db.Inventories.Find(i => i.Id == inventoryId).FirstOrDefaultAsync();

            if (inventory is null)
            {
                return NotFound();
            }

            var book = await Db.Books.Find(b => b.Id == inventory.BookId).FirstOrDefaultAsync();

            if (book is null)
            {
                return NotFound();
            }

            return View(new InventoryEditViewModel
            {
                InventoryId = inventory.Id,
                BookId = book.Id,
                BranchId = inventory.BranchId,
                Title = book.Title,
                Authors = string.Join(", ", book.Authors),
                Isbn13 = book.Isbn13,
                Genre = book.Genre,
                Language = book.Language,
                PageCount = book.PageCount,
                TotalCopies = inventory.TotalCopies,
                ShelfLocation = inventory.ShelfLocation,
                ReorderThreshold = inventory.ReorderThreshold
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(InventoryEditViewModel model)
        {
            var inventory = await Db.Inventories.Find(i => i.Id == model.InventoryId).FirstOrDefaultAsync();

            if (inventory is null)
            {
                return NotFound();
            }

            var copiesOnLoan = inventory.TotalCopies - inventory.AvailableCount;

            if (model.TotalCopies < copiesOnLoan)
            {
                ModelState.AddModelError(nameof(model.TotalCopies), $"At least {copiesOnLoan} copies are checked out or held.");
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var difference = model.TotalCopies - inventory.TotalCopies;

            await Db.Inventories.UpdateOneAsync(i => i.Id == inventory.Id, Builders<Inventory>.Update
                .Set(i => i.TotalCopies, model.TotalCopies)
                .Inc(i => i.AvailableCount, difference)
                .Set(i => i.ShelfLocation, model.ShelfLocation.Trim())
                .Set(i => i.ReorderThreshold, model.ReorderThreshold)
                .Set(i => i.UpdatedAt, DateTime.UtcNow));

            TempData["InventoryMessage"] = "Inventory updated.";

            return RedirectToAction(nameof(Index));
        }

        private async Task FillBranchesAsync(AddBooksViewModel model)
        {
            var branches = await Db.Branches.Find(_ => true).SortBy(b => b.Name).ToListAsync();

            model.Branches = branches.Select(b => new BranchOptionViewModel
            {
                Id = b.Id,
                Name = b.Name,
                Code = b.Code,
                City = b.Address.City
            }).ToList();
        }
    }
}
