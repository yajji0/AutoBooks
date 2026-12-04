using AutoBooks.Data;
using AutoBooks.Models;
using AutoBooks.ViewModels.Discover;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Bson;
using MongoDB.Driver;
using System.Security.Claims;
using System.Text.RegularExpressions;

namespace AutoBooks.Controllers
{
    public class DiscoverController : Controller
    {
        private readonly MongoDBContext _db;

        public DiscoverController(MongoDBContext db)
        {
            _db = db;
        }

        [HttpGet]
        public async Task<IActionResult> Index(
            string? q,
            string? author,
            string? genre,
            string? language,
            string? branch,
            string? sort,
            int page = 1)
        {
            var model = new BookSearchViewModel
            {
                Query = q?.Trim() ?? string.Empty,
                AuthorFilter = author?.Trim() ?? string.Empty,
                GenreFilter = genre ?? string.Empty,
                LanguageFilter = language ?? string.Empty,
                BranchId = branch ?? string.Empty,
                Sort = string.IsNullOrEmpty(sort) ? "relevance" : sort,
                Page = page < 1 ? 1 : page
            };

            ObjectId? branchFilter = ObjectId.TryParse(model.BranchId, out var branchId) ? branchId : null;

            var branches = await _db.Branches.Find(_ => true).SortBy(b => b.Name).ToListAsync();
            var branchNames = branches.ToDictionary(b => b.Id, b => b.Name);

            model.AvailableBranches = branches
                .Select(b => new BranchOption { Id = b.Id.ToString(), Name = b.Name })
                .ToList();

            model.AvailableGenres = await DistinctValuesAsync(b => b.Genre);
            model.AvailableLanguages = await DistinctValuesAsync(b => b.Language);

            var filters = new List<FilterDefinition<Book>>();

            if (!string.IsNullOrEmpty(model.Query))
            {
                var pattern = new BsonRegularExpression(Regex.Escape(model.Query), "i");
                filters.Add(Builders<Book>.Filter.Or(
                    Builders<Book>.Filter.Regex(b => b.Title, pattern),
                    Builders<Book>.Filter.Regex(b => b.Isbn13, pattern),
                    Builders<Book>.Filter.AnyStringIn(b => b.Authors, pattern)));
            }

            if (!string.IsNullOrEmpty(model.AuthorFilter))
            {
                filters.Add(Builders<Book>.Filter.AnyStringIn(
                    b => b.Authors,
                    new BsonRegularExpression(Regex.Escape(model.AuthorFilter), "i")));
            }

            if (!string.IsNullOrEmpty(model.GenreFilter))
            {
                filters.Add(Builders<Book>.Filter.Eq(b => b.Genre, model.GenreFilter));
            }

            if (!string.IsNullOrEmpty(model.LanguageFilter))
            {
                filters.Add(Builders<Book>.Filter.Eq(b => b.Language, model.LanguageFilter));
            }

            if (branchFilter is not null)
            {
                var branchBookIds = await _db.Inventories
                    .Distinct(i => i.BookId, Builders<Inventory>.Filter.Eq(i => i.BranchId, branchFilter.Value))
                    .ToListAsync();

                filters.Add(Builders<Book>.Filter.In(b => b.Id, branchBookIds));
            }

            var filter = filters.Count == 0
                ? Builders<Book>.Filter.Empty
                : Builders<Book>.Filter.And(filters);

            var query = model.Sort == "newest"
                ? _db.Books.Find(filter).SortByDescending(b => b.CreatedAt)
                : _db.Books.Find(filter).SortBy(b => b.Title);

            model.TotalResults = (int)await _db.Books.CountDocumentsAsync(filter);

            var books = await query
                .Skip((model.Page - 1) * model.PageSize)
                .Limit(model.PageSize)
                .ToListAsync();

            var bookIds = books.Select(b => b.Id).ToList();

            var inventoryFilter = Builders<Inventory>.Filter.In(i => i.BookId, bookIds);
            if (branchFilter is not null)
            {
                inventoryFilter &= Builders<Inventory>.Filter.Eq(i => i.BranchId, branchFilter.Value);
            }

            var inventories = await _db.Inventories.Find(inventoryFilter).ToListAsync();

            model.SearchResults = books.Select(book =>
            {
                var copies = inventories.Where(i => i.BookId == book.Id).ToList();
                var best = copies.OrderByDescending(i => i.AvailableCount).FirstOrDefault();
                var branchName = best is not null && branchNames.TryGetValue(best.BranchId, out var name) ? name : string.Empty;

                return new BookCardViewModel
                {
                    Id = book.Id,
                    Title = book.Title,
                    Isbn13 = book.Isbn13,
                    Authors = book.Authors,
                    CoverUrl = book.CoverUrl,
                    Genre = book.Genre,
                    Language = book.Language,
                    PageCount = book.PageCount,
                    AvailableCount = copies.Sum(i => i.AvailableCount),
                    TotalCopies = copies.Sum(i => i.TotalCopies),
                    BranchName = branchName,
                    ShelfLocation = best?.ShelfLocation ?? string.Empty
                };
            }).ToList();

            return View(model);
        }

        [HttpGet]
        public async Task<IActionResult> Details(string id)
        {
            if (!ObjectId.TryParse(id, out var bookId))
            {
                return NotFound();
            }

            var book = await _db.Books.Find(b => b.Id == bookId).FirstOrDefaultAsync();

            if (book is null)
            {
                return NotFound();
            }

            var inventories = await _db.Inventories.Find(i => i.BookId == bookId).ToListAsync();
            var branchIds = inventories.Select(i => i.BranchId).Distinct().ToList();
            var branches = await _db.Branches.Find(Builders<Branch>.Filter.In(b => b.Id, branchIds)).ToListAsync();

            var model = new BookDetailViewModel
            {
                Id = book.Id,
                Title = book.Title,
                Subtitle = book.Subtitle ?? string.Empty,
                Authors = book.Authors,
                Description = book.Description,
                CoverUrl = book.CoverUrl,
                Genre = book.Genre,
                Categories = book.Categories,
                Publisher = book.Publisher,
                PublishedYear = book.PublishedYear,
                Edition = book.Edition,
                Isbn13 = book.Isbn13,
                Isbn10 = book.Isbn10,
                PageCount = book.PageCount,
                Language = book.Language,
                QueueLength = (int)await _db.Reservations.CountDocumentsAsync(
                    r => r.BookId == bookId && r.Status == "pending")
            };

            model.Branches = inventories.Select(inventory =>
            {
                var branch = branches.FirstOrDefault(b => b.Id == inventory.BranchId);

                return new BranchAvailability
                {
                    BranchId = inventory.BranchId,
                    BranchName = branch?.Name ?? string.Empty,
                    Address = branch is null ? string.Empty : FormatAddress(branch.Address),
                    Phone = branch?.Contact.Phone ?? string.Empty,
                    ShelfLocation = inventory.ShelfLocation,
                    TotalCopies = inventory.TotalCopies,
                    AvailableCount = inventory.AvailableCount,
                    IsOpenNow = branch is not null && IsOpenNow(branch.OperatingHours)
                };
            }).ToList();

            var userId = CurrentUserId();

            if (userId is not null)
            {
                model.HasActiveLoan = await _db.Loans.CountDocumentsAsync(
                    l => l.UserId == userId.Value && l.BookId == bookId && l.ReturnedAt == null) > 0;

                model.HasReservation = await _db.Reservations.CountDocumentsAsync(
                    r => r.UserId == userId.Value && r.BookId == bookId && r.Status == "pending") > 0;
            }

            return View(model);
        }

        private async Task<List<string>> DistinctValuesAsync(
            System.Linq.Expressions.Expression<Func<Book, string>> field)
        {
            var values = await (await _db.Books.DistinctAsync(
                field,
                Builders<Book>.Filter.Ne(field, string.Empty))).ToListAsync();

            return values.Where(value => !string.IsNullOrWhiteSpace(value)).OrderBy(value => value).ToList();
        }

        private ObjectId? CurrentUserId()
        {
            var id = User.FindFirstValue(ClaimTypes.NameIdentifier);

            return ObjectId.TryParse(id, out var userId) ? userId : null;
        }

        private static string FormatAddress(BranchAddress address)
        {
            return string.Join(", ", new[] { address.Street, address.District, address.City }
                .Where(part => !string.IsNullOrWhiteSpace(part)));
        }

        private static bool IsOpenNow(List<OperatingHours> hours)
        {
            var today = DateTime.Now.DayOfWeek.ToString();
            var entry = hours.FirstOrDefault(h => string.Equals(h.Day, today, StringComparison.OrdinalIgnoreCase));

            if (entry is null || entry.Closed ||
                !TimeSpan.TryParse(entry.Open, out var opens) ||
                !TimeSpan.TryParse(entry.Close, out var closes))
            {
                return false;
            }

            var now = DateTime.Now.TimeOfDay;

            return opens <= closes
                ? now >= opens && now < closes
                : now >= opens || now < closes;
        }
    }
}
