using AutoBooks.Data;
using AutoBooks.Models;
using AutoBooks.ViewModels.Discover;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using MongoDB.Bson;
using AutoBooks.Services;
using MongoDB.Driver;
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
        [EnableRateLimiting("discover-search")]
        public async Task<IActionResult> Index(string? q, string? author, string? genre, string? language, string? sort, int page = 1)
        {
            var model = new BookSearchViewModel
            {
                Query = SearchLimits.Cap(q),
                Author = SearchLimits.Cap(author),
                Genre = SearchLimits.Cap(genre),
                Language = SearchLimits.Cap(language),
                Sort = string.IsNullOrEmpty(sort) ? "title-az" : sort
            };

            var activeBook = Builders<Book>.Filter.Ne(b => b.IsArchived, true);
            var genres = await _db.Books.DistinctAsync(b => b.Genre, Builders<Book>.Filter.And(activeBook, Builders<Book>.Filter.Ne(b => b.Genre, string.Empty)));
            model.AvailableGenres = (await genres.ToListAsync())
                .SelectMany(value => value.Split(','))
                .Select(value => value.Trim())
                .Where(value => !string.IsNullOrWhiteSpace(value))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(value => value, StringComparer.OrdinalIgnoreCase)
                .ToList();

            var languages = await _db.Books.DistinctAsync(b => b.Language, Builders<Book>.Filter.And(activeBook, Builders<Book>.Filter.Ne(b => b.Language, string.Empty)));
            model.AvailableLanguages = (await languages.ToListAsync())
                .Where(value => !string.IsNullOrWhiteSpace(value))
                .OrderBy(value => value)
                .ToList();

            var filters = new List<FilterDefinition<Book>> { activeBook };

            if (!string.IsNullOrEmpty(model.Query))
            {
                var pattern = new BsonRegularExpression(Regex.Escape(model.Query), "i");

                filters.Add(Builders<Book>.Filter.Or(
                    Builders<Book>.Filter.Regex(b => b.Title, pattern),
                    Builders<Book>.Filter.Regex(b => b.Isbn13, pattern),
                    Builders<Book>.Filter.AnyStringIn(b => b.Authors, pattern)));
            }

            if (!string.IsNullOrEmpty(model.Author))
            {
                var pattern = new BsonRegularExpression(Regex.Escape(model.Author), "i");

                filters.Add(Builders<Book>.Filter.AnyStringIn(b => b.Authors, pattern));
            }

            if (!string.IsNullOrEmpty(model.Genre))
            {
                filters.Add(Builders<Book>.Filter.Eq(b => b.Genre, model.Genre));
            }

            if (!string.IsNullOrEmpty(model.Language))
            {
                filters.Add(Builders<Book>.Filter.Eq(b => b.Language, model.Language));
            }

            var filter = filters.Count == 0
                ? Builders<Book>.Filter.Empty
                : Builders<Book>.Filter.And(filters);

  
            model.TotalCount = (int)await _db.Books.CountDocumentsAsync(filter);
            model.Page = SearchLimits.CapPage(page);

            if (model.TotalPages > 0 && model.Page > model.TotalPages)
            {
                model.Page = model.TotalPages;
            }

            var sortBy = model.Sort switch
            {
                "title-za" => Builders<Book>.Sort.Descending(b => b.Title),
                "newest" => Builders<Book>.Sort.Descending(b => b.PublishedYear),
                "oldest" => Builders<Book>.Sort.Ascending(b => b.PublishedYear),
                "author-az" => Builders<Book>.Sort.Ascending(b => b.Authors),
                _ => Builders<Book>.Sort.Ascending(b => b.Title)
            };

            var findOptions = new FindOptions
            {
                Collation = new Collation("en", strength: CollationStrength.Secondary)
            };

            var pageBooks = await _db.Books.Find(filter, findOptions)
                .Sort(sortBy)
                .Skip((model.Page - 1) * model.PageSize)
                .Limit(model.PageSize)
                .ToListAsync();

            var inventories = await _db.Inventories
                .Find(Builders<Inventory>.Filter.And(
                    Builders<Inventory>.Filter.In(i => i.BookId, pageBooks.Select(b => b.Id)),
                    Builders<Inventory>.Filter.Ne(i => i.IsArchived, true)))
                .ToListAsync();

            model.Results = pageBooks.Select(book =>
            {
                var copies = inventories.Where(i => i.BookId == book.Id).ToList();

                return new BookCardViewModel
                {
                    Id = book.Id,
                    Title = book.Title,
                    Authors = book.Authors,
                    CoverUrl = CoverUrl.ForList(book.CoverUrl),
                    Genre = book.Genre,
                    PublishedYear = book.PublishedYear,
                    AvailableCount = copies.Sum(i => i.AvailableCount),
                    TotalCopies = copies.Sum(i => i.TotalCopies)
                };
            }).ToList();

            return await PartialHelper.PartialOrView(this, "_DiscoverResults", model);
        }

        [HttpGet]
        public async Task<IActionResult> Details(string id)
        {
            if (!ObjectId.TryParse(id, out var bookId))
            {
                return NotFound();
            }

            var book = await _db.Books.Find(b => b.Id == bookId && !b.IsArchived).FirstOrDefaultAsync();

            if (book is null)
            {
                return NotFound();
            }

            var inventories = await _db.Inventories.Find(i => i.BookId == bookId && !i.IsArchived).ToListAsync();

            var model = new BookDetailViewModel
            {
                Id = book.Id,
                Title = book.Title,
                Subtitle = book.Subtitle ?? string.Empty,
                Authors = book.Authors,
                Description = book.Description,
                CoverUrl = CoverUrl.ForDetail(book.CoverUrl),
                Genre = book.Genre,
                Publisher = book.Publisher,
                PublishedYear = book.PublishedYear,
                Isbn13 = book.Isbn13,
                PageCount = book.PageCount,
                Language = book.Language,
                AvailableCount = inventories.Sum(i => i.AvailableCount),
                TotalCopies = inventories.Sum(i => i.TotalCopies),
                ShelfLocation = inventories.FirstOrDefault()?.ShelfLocation ?? string.Empty
            };

            return View(model);
        }
    }
}
