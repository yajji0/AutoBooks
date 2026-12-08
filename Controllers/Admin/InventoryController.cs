using AutoBooks.Data;
using AutoBooks.Models;
using AutoBooks.Services;
using AutoBooks.ViewModels.Admin;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Bson;
using MongoDB.Driver;
using System.Text.Json;
using System.Net.Http;
using System.Text.RegularExpressions;

namespace AutoBooks.Controllers.Admin
{
    public class InventoryController : AdminControllerBase
    {
        private readonly InventoryService _inventory;

        public InventoryController(MongoDBContext db, InventoryService inventory) : base(db)
        {
            _inventory = inventory;
        }

        [HttpGet]
        public async Task<IActionResult> Index(string? search, string? status, int page = 1)
        {
            var model = new InventoryListViewModel
            {
                Search = search?.Trim() ?? string.Empty,
                StatusFilter = status ?? string.Empty,
                Page = page < 1 ? 1 : page
            };

            var inventory = await Db.Inventories.Find(_ => true).ToListAsync();
            var bookIds = inventory.Select(i => i.BookId).Distinct().ToList();
            var books = await Db.Books.Find(Builders<Book>.Filter.In(b => b.Id, bookIds)).ToListAsync();
            var bookLookup = books.ToDictionary(b => b.Id);

            var rows = inventory
                .Select(i =>
                {
                    var book = bookLookup.ContainsKey(i.BookId) ? bookLookup[i.BookId] : null;

                    return new InventoryRowViewModel
                    {
                        InventoryId = i.Id,
                        BookId = book?.Id ?? ObjectId.Empty,
                        Title = book?.Title ?? string.Empty,
                        Authors = book?.Authors ?? new List<string>(),
                        Isbn13 = book?.Isbn13 ?? string.Empty,
                        Genre = book?.Genre ?? string.Empty,
                        ShelfLocation = i.ShelfLocation,
                        AvailableCount = i.AvailableCount,
                        OnLoanCount = i.OnLoanCount,
                        TotalCopies = i.TotalCopies,
                        MinimumStockLevel = i.MinimumStockLevel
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
        public IActionResult Add()
        {
            return View(new AddBooksViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Add(AddBooksViewModel model)
        {
            if (string.IsNullOrWhiteSpace(model.Title))
            {
                ModelState.AddModelError(nameof(model.Title), "A title is required.");
            }

            if (model.CopiesReceived < 1)
            {
                ModelState.AddModelError(nameof(model.CopiesReceived), "Enter at least one copy.");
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
                    CoverUrl = model.CoverImageUrl,
                    UpdatedAt = now
                };

                await Db.Books.InsertOneAsync(book);
            }

            await _inventory.AddCopiesAsync(book.Id, model.CopiesReceived, model.ShelfLocation);

            await WriteAuditAsync(
                "add",
                "book",
                book.Id,
                $"{model.CopiesReceived} copies of \"{book.Title}\" added");

            TempData["InventoryMessage"] = $"{model.CopiesReceived} copies added.";

            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        public async Task<IActionResult> LookupIsbn(string isbn)
        {
            if (string.IsNullOrWhiteSpace(isbn))
            {
                return BadRequest(new { message = "ISBN is required." });
            }

            var clean = new string(isbn.Where(char.IsDigit).ToArray());

            if (clean.Length != 10 && clean.Length != 13)
            {
                return BadRequest(new { message = "ISBN must be 10 or 13 digits." });
            }

            var key = $"ISBN:{clean}";
            var url = $"https://openlibrary.org/api/books?bibkeys={Uri.EscapeDataString(key)}&format=json&jscmd=data";

            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };

            using var response = await http.GetAsync(url);

            if (!response.IsSuccessStatusCode)
            {
                return StatusCode(502, new { message = "Lookup service unavailable." });
            }

            using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());

            if (!doc.RootElement.TryGetProperty(key, out var book))
            {
                return NotFound(new { message = "No match found for that ISBN." });
            }

            var title = book.TryGetProperty("title", out var t) ? t.GetString() ?? string.Empty : string.Empty;

            var authors = book.TryGetProperty("authors", out var a)
                ? a.EnumerateArray()
                    .Select(x => x.GetProperty("name").GetString())
                    .Where(s => !string.IsNullOrWhiteSpace(s))
                    .ToList()
                : new List<string?>();

            var authorText = string.Join(", ", authors!);

            var year = 0;

            if (book.TryGetProperty("publish_date", out var pd))
            {
                var s = pd.GetString() ?? string.Empty;
                var m = Regex.Match(s, @"\d{4}");

                if (m.Success)
                {
                    int.TryParse(m.Value, out year);
                }
            }

            var pages = 0;
            var genre = string.Empty;

            if (book.TryGetProperty("number_of_pages", out var np) && np.ValueKind == JsonValueKind.Number)
            {
                pages = np.GetInt32();
            }

            var coverImageUrl = string.Empty;

            if (book.TryGetProperty("cover", out var covers))
            {
                var best = covers.EnumerateObject()
                    .Where(c => c.Value.ValueKind == JsonValueKind.String && Uri.TryCreate(c.Value.GetString(), UriKind.Absolute, out _))
                    .Select(c => (Size: c.Name, Url: c.Value.GetString()!))
                    .OrderByDescending(c => c.Size == "large" ? 3 : c.Size == "medium" ? 2 : c.Size == "small" ? 1 : 0)
                    .FirstOrDefault();

                if (best.Size is not null)
                {
                    coverImageUrl = best.Url;
                }
            }

            return Json(new
            {
                isbn = clean,
                title,
                authors = authorText,
                publishedYear = year,
                pageCount = pages,
                genre,
                category = genre,
                coverImageUrl
            });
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
                Title = book.Title,
                Authors = string.Join(", ", book.Authors),
                Isbn13 = book.Isbn13,
                Genre = book.Genre,
                Language = book.Language,
                PageCount = book.PageCount,
                TotalCopies = inventory.TotalCopies,
                AvailableCount = inventory.AvailableCount,
                OnLoanCount = inventory.OnLoanCount,
                ShelfLocation = inventory.ShelfLocation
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

            if (model.TotalCopies < inventory.OnLoanCount)
            {
                ModelState.AddModelError(
                    nameof(model.TotalCopies),
                    $"At least {inventory.OnLoanCount} copies are currently borrowed.");
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var updated = await _inventory.SetTotalCopiesAsync(inventory.Id, model.TotalCopies, model.ShelfLocation);

            if (!updated)
            {
                ModelState.AddModelError(nameof(model.TotalCopies), "The stock change could not be applied.");
                return View(model);
            }

            await WriteAuditAsync(
                "update",
                "inventory",
                inventory.Id,
                $"\"{model.Title}\" stock set to {model.TotalCopies}");

            TempData["InventoryMessage"] = "Inventory updated.";

            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        [Authorize(Roles = StaffRoles.Admin)]
        public async Task<IActionResult> Delete(string id)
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

            return View(new InventoryDeleteViewModel
            {
                InventoryId = inventory.Id,
                BookId = book.Id,
                Title = book.Title,
                Authors = book.Authors,
                Isbn13 = book.Isbn13,
                ShelfLocation = inventory.ShelfLocation,
                TotalCopies = inventory.TotalCopies,
                OnLoanCount = inventory.OnLoanCount,
                ActiveLoans = await CountActiveLoansAsync(book.Id)
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = StaffRoles.Admin)]
        public async Task<IActionResult> DeleteConfirmed(string id)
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

            if (await CountActiveLoansAsync(book.Id) > 0)
            {
                TempData["InventoryMessage"] = $"\"{book.Title}\" still has copies on loan. Take them back first.";

                return RedirectToAction(nameof(Index));
            }

            await Db.Inventories.DeleteManyAsync(i => i.BookId == book.Id);
            await Db.Books.DeleteOneAsync(b => b.Id == book.Id);

            await WriteAuditAsync(
                "delete",
                "book",
                book.Id,
                $"\"{book.Title}\" removed with {inventory.TotalCopies} copies");

            TempData["InventoryMessage"] = $"\"{book.Title}\" was removed from the catalogue.";

            return RedirectToAction(nameof(Index));
        }

        private Task<long> CountActiveLoansAsync(ObjectId bookId)
        {
            return Db.Loans.Find(l => l.BookId == bookId && l.ReturnedAt == null).CountDocumentsAsync();
        }
    }
}
