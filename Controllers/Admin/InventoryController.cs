using AutoBooks.Data;
using AutoBooks.Models;
using AutoBooks.Services;
using AutoBooks.ViewModels.Admin;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Bson;
using MongoDB.Driver;
using System.Text.RegularExpressions;

namespace AutoBooks.Controllers.Admin
{
    public class InventoryController : AdminControllerBase
    {
        private readonly InventoryService _inventory;
        private readonly BookLookupService _lookup;
        private readonly ILogger<InventoryController> _logger;

        public InventoryController(
            MongoDBContext db,
            InventoryService inventory,
            BookLookupService lookup,
            ILogger<InventoryController> logger) : base(db)
        {
            _inventory = inventory;
            _lookup = lookup;
            _logger = logger;
        }

        [HttpGet]
        public async Task<IActionResult> Index(string? search, string? availability, int page = 1)
        {
            // Old status links: available -> onshelf, out -> out (only when availability is not set).
            if (string.IsNullOrWhiteSpace(availability))
            {
                var oldStatus = Request.Query["status"].ToString().Trim().ToLowerInvariant();
                availability = oldStatus switch
                {
                    "available" or "onshelf" => InventoryAvailability.OnShelf,
                    "out" => InventoryAvailability.Out,
                    "out of stock" => InventoryAvailability.Out,
                    _ => availability
                };
            }

            var model = new InventoryListViewModel
            {
                Search = search?.Trim() ?? string.Empty,
                AvailabilityFilter = InventoryAvailability.Normalize(availability),
                Page = page < 1 ? 1 : page
            };


            var bookFilter = Builders<Book>.Filter.Empty;

            if (!string.IsNullOrEmpty(model.Search))
            {
                var pattern = new BsonRegularExpression(Regex.Escape(model.Search), "i");
                bookFilter = Builders<Book>.Filter.Or(
                    Builders<Book>.Filter.Regex(b => b.Title, pattern),
                    Builders<Book>.Filter.Regex(b => b.Isbn13, pattern),
                    Builders<Book>.Filter.AnyStringIn(b => b.Authors, pattern));
            }

            var books = await Db.Books.Find(bookFilter).ToListAsync();
            var inventoryFilter = Builders<Inventory>.Filter.In(i => i.BookId, books.Select(b => b.Id));

            inventoryFilter &= InventoryAvailability.FilterFor(model.AvailabilityFilter);

            var inventory = await Db.Inventories.Find(inventoryFilter).ToListAsync();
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

            model.TotalCount = rows.Count;

            if (model.TotalPages > 0 && model.Page > model.TotalPages)
            {
                model.Page = model.TotalPages;
            }

            model.Rows = rows
                .OrderBy(r => r.Title)
                .Skip((model.Page - 1) * model.PageSize)
                .Take(model.PageSize)
                .ToList();

            return View(model);
        }


        private async Task<(List<string> Genres, List<string> Categories, List<string> Languages)> WordSuggestionsAsync()
        {
            var genres = await (await Db.Books.DistinctAsync(b => b.Genre, FilterDefinition<Book>.Empty)).ToListAsync();
            var languages = await (await Db.Books.DistinctAsync(b => b.Language, FilterDefinition<Book>.Empty)).ToListAsync();
            var categories = (await Db.Books.Find(FilterDefinition<Book>.Empty).Project(b => b.Categories).ToListAsync())
                .SelectMany(c => c ?? new List<string>());
            return (
                BookFormValidator.Suggestions(BookFormValidator.GenreStarters, genres),
                BookFormValidator.Suggestions(BookFormValidator.GenreStarters, categories),
                BookFormValidator.Suggestions(BookFormValidator.LanguageStarters, languages));
        }

        private async Task ApplyWordsAsync(string genre, string category, string language, Book? book)
        {
            if (book is null) return;
            book.Genre = genre;
            book.Categories = string.IsNullOrWhiteSpace(category) ? new List<string>() : new List<string> { category };
            book.Language = language;
            book.UpdatedAt = DateTime.UtcNow;
            await Db.Books.ReplaceOneAsync(b => b.Id == book.Id, book);
        }

        [HttpGet]
        public async Task<IActionResult> Add()
        {
            var (genres, categories, languages) = await WordSuggestionsAsync();
            var model = new AddBooksViewModel
            {
                Genres = genres,
                Categories = categories,
                Languages = languages
            };
            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Add(AddBooksViewModel model)
        {
            model.Title = BookFormValidator.Collapse(model.Title);
            model.Authors = BookFormValidator.Collapse(model.Authors);
            model.Publisher = BookFormValidator.Collapse(model.Publisher);
            model.Genre = BookFormValidator.FreeText(model.Genre, 500);
            model.Category = BookFormValidator.FreeText(model.Category, 500);
            model.Language = BookFormValidator.FreeText(model.Language, 500);
            model.ShelfLocation = BookFormValidator.Collapse(model.ShelfLocation);
            model.CoverImageUrl = (model.CoverImageUrl ?? string.Empty).Trim();
            model.Description = BookFormValidator.FreeText(model.Description, 5000);

            var problem = BookFormValidator.Check(model.Isbn, model.Title, model.Authors, model.Publisher,
                model.PublishedYear, model.PageCount, model.ShelfLocation, model.CoverImageUrl,
                model.CopiesReceived, 0);

            if (problem is not null)
            {
                var field = problem.StartsWith("This ISBN") ? nameof(model.Isbn)
                    : problem.StartsWith("Title") ? nameof(model.Title)
                    : problem.StartsWith("Authors") ? nameof(model.Authors)
                    : problem.StartsWith("Publisher") ? nameof(model.Publisher)
                    : problem.StartsWith("Published") ? nameof(model.PublishedYear)
                    : problem.StartsWith("Pages") ? nameof(model.PageCount)
                    : problem.StartsWith("Copies") ? nameof(model.CopiesReceived)
                    : problem.StartsWith("Shelf") ? nameof(model.ShelfLocation)
                    : problem.StartsWith("Cover") ? nameof(model.CoverImageUrl)
                    : string.Empty;
                ModelState.AddModelError(field, problem);
            }

            if (!ModelState.IsValid)
            {
                var (genres, categories, languages) = await WordSuggestionsAsync();
                model.Genres = genres;
                model.Categories = categories;
                model.Languages = languages;
                return View(model);
            }

            var now = DateTime.UtcNow;
            var entered = (model.Isbn ?? string.Empty).Trim();
            var isbn = BookLookupService.NormalizeIsbn(entered);

            if (isbn.Length == 0)
            {
                isbn = entered;
            }

            try
            {
                var book = string.IsNullOrEmpty(isbn)
                    ? null
                    : await Db.Books
                        .Find(b => b.Isbn13 == isbn || b.Isbn10 == isbn || b.Isbn13 == entered)
                        .FirstOrDefaultAsync();

                var existing = book is not null;

                if (book is null)
                {
                    book = new Book
                    {
                        Title = model.Title.Trim(),
                        Isbn13 = isbn,
                        Isbn10 = BookLookupService.ToIsbn10(isbn),
                        Authors = (model.Authors ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList(),
                        Categories = string.IsNullOrWhiteSpace(model.Category) ? new List<string>() : new List<string> { model.Category },
                        Genre = (model.Genre ?? string.Empty).Trim(),
                        Language = (model.Language ?? string.Empty).Trim(),
                        Publisher = (model.Publisher ?? string.Empty).Trim(),
                        Description = (model.Description ?? string.Empty).Trim(),
                        PublishedYear = model.PublishedYear ?? 0,
                        PageCount = model.PageCount ?? 0,
                        CreatedAt = now,
                        CoverUrl = string.IsNullOrWhiteSpace(model.CoverImageUrl)
                            ? BookLookupService.PlaceholderCover
                            : model.CoverImageUrl.Trim(),
                        UpdatedAt = now
                    };

                    await Db.Books.InsertOneAsync(book);
                }

                await _inventory.AddCopiesAsync(book.Id, model.CopiesReceived, model.ShelfLocation);

                await WriteAuditAsync(
                    AuditActions.Add,
                    AuditEntities.Book,
                    book.Id,
                    existing
                        ? $"{model.CopiesReceived} copies added to existing book \"{book.Title}\""
                        : $"{model.CopiesReceived} copies of \"{book.Title}\" added");

                TempData["InventoryMessage"] = existing
                    ? $"Book saved. {model.CopiesReceived} copies added to \"{book.Title}\", which was already in the catalogue."
                    : $"Book saved. {model.CopiesReceived} copies of \"{book.Title}\" added.";

                return RedirectToAction(nameof(Add));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Adding book \"{Title}\" (ISBN {Isbn}) failed.", model.Title, entered);
                ModelState.AddModelError(string.Empty, "The book could not be saved. Please try again.");
                return View(model);
            }
        }

        [HttpGet]
        public async Task<IActionResult> LookupIsbn(string isbn)
        {
            if (!IsbnValidator.IsValid(isbn))
            {
                return BadRequest(new { message = IsbnValidator.InvalidMessage });
            }

            var result = await _lookup.LookupAsync(isbn);

            if (string.IsNullOrEmpty(result.Isbn13))
            {
                return BadRequest(new { message = result.Message });
            }

            return Json(new
            {
                isbn = result.Isbn13,
                isbn10 = result.Isbn10,
                result.Title,
                authors = string.Join(", ", result.Authors),
                result.Publisher,
                result.PublishedYear,
                result.PageCount,
                result.Description,
                result.CoverImageUrl,
                result.Language,
                result.Genre,
                result.Category,
                result.Sources,
                result.Missing,
                result.Found,
                result.Message,
                result.IsExisting,
                result.ExistingTotalCopies
            });
        }

        [HttpGet]
        public async Task<IActionResult> Edit(string id, string? returnUrl)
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

            var (genres, categories, languages) = await WordSuggestionsAsync();

            return View(new InventoryEditViewModel
            {
                InventoryId = inventory.Id,
                BookId = book.Id,
                Title = book.Title,
                Authors = string.Join(", ", book.Authors),
                Isbn13 = book.Isbn13,
                Genre = book.Genre,
                Category = string.Join(", ", book.Categories ?? new List<string>()),
                Language = book.Language,
                Genres = genres,
                Categories = categories,
                Languages = languages,
                PageCount = book.PageCount,
                TotalCopies = inventory.TotalCopies,
                AvailableCount = inventory.AvailableCount,
                OnLoanCount = inventory.OnLoanCount,
                MinimumStockLevel = inventory.MinimumStockLevel,
                ShelfLocation = inventory.ShelfLocation,
                ReturnUrl = returnUrl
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

            var book = await Db.Books.Find(b => b.Id == inventory.BookId).FirstOrDefaultAsync();

            if (book is not null)
            {
                model.Title = book.Title;
                model.Authors = string.Join(", ", book.Authors);
                model.Isbn13 = book.Isbn13;
                model.Genre = BookFormValidator.FreeText(model.Genre, 500);
                model.Category = BookFormValidator.FreeText(model.Category, 500);
                model.Language = BookFormValidator.FreeText(model.Language, 500);
                model.PageCount = book.PageCount;
            }

            if (model.TotalCopies < inventory.OnLoanCount)
            {
                ModelState.AddModelError(
                    nameof(model.TotalCopies),
                    $"At least {inventory.OnLoanCount} copies are currently borrowed.");
            }

            if (model.MinimumStockLevel < 0 || model.MinimumStockLevel > 100)
            {
                ModelState.AddModelError(nameof(model.MinimumStockLevel), "Low stock level must be 0 to 100.");
            }

            model.ShelfLocation = BookFormValidator.Collapse(model.ShelfLocation);

            if (!BookFormValidator.ValidShelf(model.ShelfLocation))
            {
                ModelState.AddModelError(nameof(model.ShelfLocation), "Shelf location may use only letters, numbers, dashes, dots, and spaces (max 20).");
            }

            if (model.TotalCopies < 1 || model.TotalCopies > 999)
            {
                ModelState.AddModelError(nameof(model.TotalCopies), "Total copies must be 1 to 999.");
            }




            if (!ModelState.IsValid)
            {
                var (genres, categories, languages) = await WordSuggestionsAsync();
                model.Genres = genres;
                model.Categories = categories;
                model.Languages = languages;
                return View(model);
            }

            await ApplyWordsAsync(model.Genre, model.Category, model.Language, book);

            try
            {
                var updated = await _inventory.SetTotalCopiesAsync(inventory.Id, model.TotalCopies, model.MinimumStockLevel, model.ShelfLocation);

                if (!updated)
                {
                    ModelState.AddModelError(nameof(model.TotalCopies), "The stock change could not be applied.");
                    return View(model);
                }

                await WriteAuditAsync(
                    AuditActions.Update,
                    AuditEntities.Inventory,
                    inventory.Id,
                    $"\"{book?.Title}\" stock set to {model.TotalCopies}");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Updating stock for inventory {InventoryId} failed.", inventory.Id);
                ModelState.AddModelError(string.Empty, "The stock change could not be saved. Please try again.");
                return View(model);
            }

            TempData["InventoryMessage"] = "Book saved. Inventory updated.";

            return RedirectToBack(model.ReturnUrl);
        }

        [HttpGet]
        [Authorize(Roles = StaffRoles.Admin)]
        public async Task<IActionResult> Delete(string id, string? returnUrl)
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
                ActiveLoans = await CountActiveLoansAsync(book.Id),
                ReturnUrl = returnUrl
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = StaffRoles.Admin)]
        public async Task<IActionResult> DeleteConfirmed(string id, string? returnUrl)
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

                return RedirectToBack(returnUrl);
            }

            try
            {
                await Db.Inventories.DeleteManyAsync(i => i.BookId == book.Id);
                await Db.Books.DeleteOneAsync(b => b.Id == book.Id);

                await WriteAuditAsync(
                    AuditActions.Delete,
                    AuditEntities.Book,
                    book.Id,
                    $"\"{book.Title}\" removed with {inventory.TotalCopies} copies");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Deleting book {BookId} failed.", book.Id);
                TempData["InventoryMessage"] = $"\"{book.Title}\" could not be deleted. Please try again.";

                return RedirectToBack(returnUrl);
            }

            TempData["InventoryMessage"] = $"\"{book.Title}\" was removed from the catalogue.";

            return RedirectToBack(returnUrl);
        }

        private IActionResult RedirectToBack(string? returnUrl)
        {
            return !string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl)
                ? LocalRedirect(returnUrl)
                : RedirectToAction(nameof(Index));
        }

        private Task<long> CountActiveLoansAsync(ObjectId bookId)
        {
            return Db.Loans.Find(l => l.BookId == bookId && l.ReturnedAt == null).CountDocumentsAsync();
        }
    }
}
