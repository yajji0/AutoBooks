using AutoBooks.Data;
using AutoBooks.Models;
using MongoDB.Driver;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace AutoBooks.Services
{
    /// <summary>
    /// Result of looking up one ISBN: merged book metadata plus where each field came from.
    /// </summary>
    public class BookLookupResult
    {
        public string Isbn10 { get; set; } = string.Empty;
        public string Isbn13 { get; set; } = string.Empty;

        public string Title { get; set; } = string.Empty;
        public List<string> Authors { get; set; } = new();
        public string Publisher { get; set; } = string.Empty;
        public int PublishedYear { get; set; }
        public int PageCount { get; set; }
        public string Description { get; set; } = string.Empty;
        public string CoverImageUrl { get; set; } = string.Empty;
        public string Language { get; set; } = string.Empty;
        public string Genre { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;

        public Dictionary<string, string> Sources { get; set; } = new();
        public List<string> Missing { get; set; } = new();

        public bool Found { get; set; }
        public string Message { get; set; } = string.Empty;

        public bool IsExisting { get; set; }
        public int ExistingTotalCopies { get; set; }
    }

    public class BookLookupService
    {
        public const string PlaceholderCover = "/media/book-placeholder.svg";

        private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(5) };

        private static readonly string[] Fields =
        {
            "title", "authors", "publisher", "year", "pages", "description", "cover", "language", "genre"
        };

        private readonly MongoDBContext _db;

        public BookLookupService(MongoDBContext db)
        {
            _db = db;
        }

        public static string NormalizeIsbn(string? isbn)
        {
            var cleaned = IsbnValidator.Clean(isbn);
            if (cleaned.Length == 10 && IsbnValidator.IsValid(cleaned))
            {
                return ToIsbn13(cleaned);
            }
            return cleaned.Length == 13 && IsbnValidator.IsValid(cleaned) ? cleaned : string.Empty;
        }

        public static string ToIsbn13(string isbn10)
        {
            var first12 = "978" + isbn10[..9];
            var sum = 0;

            for (var i = 0; i < 12; i++)
            {
                var digit = first12[i] - '0';
                sum += i % 2 == 0 ? digit : digit * 3;
            }

            return first12 + ((10 - sum % 10) % 10);
        }

        public static string ToIsbn10(string isbn13)
        {
            if (isbn13.Length != 13 || !isbn13.StartsWith("978"))
            {
                return string.Empty;
            }

            var body = isbn13[3..12];
            var sum = 0;

            for (var i = 0; i < 9; i++)
            {
                sum += (body[i] - '0') * (10 - i);
            }

            var check = (11 - sum % 11) % 11;

            return body + (check == 10 ? "X" : check.ToString());
        }

        public async Task<BookLookupResult> LookupAsync(string? isbn)
        {
            var result = new BookLookupResult();
            var isbn13 = NormalizeIsbn(isbn);

            if (isbn13.Length == 0)
            {
                result.Message = "ISBN must be 10 or 13 digits.";
                return result;
            }

            result.Isbn13 = isbn13;
            result.Isbn10 = ToIsbn10(isbn13);

            var cached = await _db.Books
                .Find(b => b.Isbn13 == isbn13 || b.Isbn10 == isbn13)
                .FirstOrDefaultAsync();

            if (cached is not null)
            {
                result.Title = cached.Title;
                result.Authors = cached.Authors;
                result.Publisher = cached.Publisher;
                result.PublishedYear = cached.PublishedYear;
                result.PageCount = cached.PageCount;
                result.Description = cached.Description;
                result.Language = cached.Language;
                result.Genre = cached.Genre;
                result.Category = string.Join(", ", cached.Categories ?? new List<string>());
                result.CoverImageUrl = string.IsNullOrWhiteSpace(cached.CoverUrl) ? string.Empty : cached.CoverUrl;

                foreach (var field in Fields)
                {
                    if (HasValue(result, field))
                    {
                        result.Sources[field] = "cache";
                    }
                }

                if (!string.IsNullOrWhiteSpace(result.Category))
                {
                    result.Sources["category"] = "cache";
                }

                result.Found = !string.IsNullOrWhiteSpace(cached.Title);
                result.IsExisting = true;

                var inventory = await _db.Inventories.Find(i => i.BookId == cached.Id).FirstOrDefaultAsync();
                result.ExistingTotalCopies = inventory?.TotalCopies ?? 0;

                return Finish(result);
            }

            var openLibrary = await FetchOpenLibraryAsync(isbn13);

            if (openLibrary is not null)
            {
                Merge(result, openLibrary, "openlibrary");
            }

            if (Fields.Any(field => !HasValue(result, field)))
            {
                var googleBooks = await FetchGoogleBooksAsync(isbn13);

                if (googleBooks is not null)
                {
                    Merge(result, googleBooks, "googlebooks");
                }
            }

            return Finish(result);
        }

        private BookLookupResult Finish(BookLookupResult result)
        {
            if (string.IsNullOrWhiteSpace(result.Title))
            {
                result.Found = false;
                result.Message = "Book not found online, please enter details manually";
                result.Missing = Fields.ToList();

                if (string.IsNullOrWhiteSpace(result.CoverImageUrl))
                {
                    result.CoverImageUrl = PlaceholderCover;
                }

                return result;
            }

            result.Found = true;

            if (string.IsNullOrWhiteSpace(result.CoverImageUrl))
            {
                result.CoverImageUrl = PlaceholderCover;
            }

            result.Missing = Fields.Where(field => !HasValue(result, field)).ToList();

            return result;
        }

        private static bool HasValue(BookLookupResult result, string field)
        {
            return field switch
            {
                "title" => !string.IsNullOrWhiteSpace(result.Title),
                "authors" => result.Authors.Count > 0,
                "publisher" => !string.IsNullOrWhiteSpace(result.Publisher),
                "year" => result.PublishedYear > 0,
                "pages" => result.PageCount > 0,
                "description" => !string.IsNullOrWhiteSpace(result.Description),
                "cover" => !string.IsNullOrWhiteSpace(result.CoverImageUrl),
                "language" => !string.IsNullOrWhiteSpace(result.Language),
                "genre" => !string.IsNullOrWhiteSpace(result.Genre),
                "category" => !string.IsNullOrWhiteSpace(result.Category),
                _ => false
            };
        }

        /// <summary>Keeps what is already there and only fills the empty fields.</summary>
        private static void Merge(BookLookupResult target, BookLookupResult source, string sourceName)
        {
            if (string.IsNullOrWhiteSpace(target.Title) && !string.IsNullOrWhiteSpace(source.Title))
            {
                target.Title = source.Title;
                target.Sources["title"] = sourceName;
            }

            if (target.Authors.Count == 0 && source.Authors.Count > 0)
            {
                target.Authors = source.Authors;
                target.Sources["authors"] = sourceName;
            }

            if (string.IsNullOrWhiteSpace(target.Publisher) && !string.IsNullOrWhiteSpace(source.Publisher))
            {
                target.Publisher = source.Publisher;
                target.Sources["publisher"] = sourceName;
            }

            if (target.PublishedYear == 0 && source.PublishedYear > 0)
            {
                target.PublishedYear = source.PublishedYear;
                target.Sources["year"] = sourceName;
            }

            if (target.PageCount == 0 && source.PageCount > 0)
            {
                target.PageCount = source.PageCount;
                target.Sources["pages"] = sourceName;
            }

            if (string.IsNullOrWhiteSpace(target.Description) && !string.IsNullOrWhiteSpace(source.Description))
            {
                target.Description = source.Description;
                target.Sources["description"] = sourceName;
            }

            if (string.IsNullOrWhiteSpace(target.CoverImageUrl) && !string.IsNullOrWhiteSpace(source.CoverImageUrl))
            {
                target.CoverImageUrl = source.CoverImageUrl;
                target.Sources["cover"] = sourceName;
            }

            if (string.IsNullOrWhiteSpace(target.Language) && !string.IsNullOrWhiteSpace(source.Language))
            {
                target.Language = source.Language;
                target.Sources["language"] = sourceName;
            }

            if (string.IsNullOrWhiteSpace(target.Genre) && !string.IsNullOrWhiteSpace(source.Genre))
            {
                target.Genre = source.Genre;
                target.Sources["genre"] = sourceName;
            }

            if (string.IsNullOrWhiteSpace(target.Category) && !string.IsNullOrWhiteSpace(source.Category))
            {
                target.Category = source.Category;
                target.Sources["category"] = sourceName;
            }
        }

        private async Task<BookLookupResult?> FetchOpenLibraryAsync(string isbn13)
        {
            try
            {
                var key = $"ISBN:{isbn13}";
                var url = $"https://openlibrary.org/api/books?bibkeys={Uri.EscapeDataString(key)}&format=json&jscmd=data";

                using var response = await Http.GetAsync(url);

                if (!response.IsSuccessStatusCode)
                {
                    return null;
                }

                using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

                if (!doc.RootElement.TryGetProperty(key, out var book))
                {
                    return null;
                }

                var result = new BookLookupResult
                {
                    Isbn13 = isbn13,
                    Title = ReadString(book, "title")
                };

                if (book.TryGetProperty("authors", out var authors) && authors.ValueKind == JsonValueKind.Array)
                {
                    result.Authors = authors.EnumerateArray()
                        .Select(x => ReadString(x, "name"))
                        .Where(name => !string.IsNullOrWhiteSpace(name))
                        .ToList();
                }

                if (book.TryGetProperty("publishers", out var publishers) && publishers.ValueKind == JsonValueKind.Array)
                {
                    result.Publisher = string.Join(", ", publishers.EnumerateArray()
                        .Select(x => ReadString(x, "name"))
                        .Where(name => !string.IsNullOrWhiteSpace(name)));
                }

                result.PublishedYear = ReadYear(ReadString(book, "publish_date"));

                if (book.TryGetProperty("number_of_pages", out var pages) && pages.ValueKind == JsonValueKind.Number)
                {
                    result.PageCount = pages.GetInt32();
                }

                if (book.TryGetProperty("languages", out var languages) && languages.ValueKind == JsonValueKind.Array)
                {
                    result.Language = languages.EnumerateArray()
                        .Select(x => ReadString(x, "name"))
                        .FirstOrDefault(name => !string.IsNullOrWhiteSpace(name)) ?? string.Empty;
                }

                if (book.TryGetProperty("subjects", out var subjects) && subjects.ValueKind == JsonValueKind.Array)
                {
                    var subjectList = subjects.EnumerateArray()
                        .Select(x => ReadString(x, "name"))
                        .Where(name => !string.IsNullOrWhiteSpace(name)
                            && !name.Contains(':')
                            && !name.StartsWith("series", StringComparison.OrdinalIgnoreCase))
                        .Select(name => name.Trim())
                        .ToList();
                    result.Genre = subjectList.FirstOrDefault() ?? string.Empty;
                    result.Category = string.Join(", ", subjectList);
                }

                result.CoverImageUrl = await OpenLibraryCoverAsync(isbn13) ?? string.Empty;

                return result;
            }
            catch
            {
                return null;
            }
        }

        private async Task<string?> OpenLibraryCoverAsync(string isbn13)
        {
            try
            {
                var url = $"https://covers.openlibrary.org/b/isbn/{isbn13}-L.jpg?default=false";

                using var request = new HttpRequestMessage(HttpMethod.Get, url);
                using var response = await Http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);

                return response.IsSuccessStatusCode ? url : null;
            }
            catch
            {
                return null;
            }
        }

        private async Task<BookLookupResult?> FetchGoogleBooksAsync(string isbn13)
        {
            try
            {
                var url = $"https://www.googleapis.com/books/v1/volumes?q=isbn:{isbn13}";

                using var response = await Http.GetAsync(url);

                if (!response.IsSuccessStatusCode)
                {
                    return null;
                }

                using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

                if (!doc.RootElement.TryGetProperty("items", out var items)
                    || items.ValueKind != JsonValueKind.Array
                    || items.GetArrayLength() == 0)
                {
                    return null;
                }

                if (!items[0].TryGetProperty("volumeInfo", out var info))
                {
                    return null;
                }

                var result = new BookLookupResult
                {
                    Isbn13 = isbn13,
                    Title = ReadString(info, "title"),
                    Publisher = ReadString(info, "publisher"),
                    Description = ReadString(info, "description"),
                    Language = ReadString(info, "language")
                };

                if (info.TryGetProperty("authors", out var authors) && authors.ValueKind == JsonValueKind.Array)
                {
                    result.Authors = authors.EnumerateArray()
                        .Select(a => a.GetString() ?? string.Empty)
                        .Where(a => !string.IsNullOrWhiteSpace(a))
                        .ToList();
                }

                result.PublishedYear = ReadYear(ReadString(info, "publishedDate"));

                if (info.TryGetProperty("pageCount", out var pages) && pages.ValueKind == JsonValueKind.Number)
                {
                    result.PageCount = pages.GetInt32();
                }

                if (info.TryGetProperty("categories", out var categories) && categories.ValueKind == JsonValueKind.Array)
                {
                    var categoryList = categories.EnumerateArray()
                        .Select(c => (c.GetString() ?? string.Empty).Trim())
                        .Where(c => c.Length > 0)
                        .ToList();
                    result.Genre = categoryList.FirstOrDefault() ?? string.Empty;
                    result.Category = string.Join(", ", categoryList);
                }

                if (info.TryGetProperty("imageLinks", out var links))
                {
                    var thumbnail = ReadString(links, "thumbnail");

                    if (string.IsNullOrWhiteSpace(thumbnail))
                    {
                        thumbnail = ReadString(links, "smallThumbnail");
                    }

                    if (!string.IsNullOrWhiteSpace(thumbnail))
                    {
                        result.CoverImageUrl = thumbnail.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
                            ? "https://" + thumbnail[7..]
                            : thumbnail;
                    }
                }

                return result;
            }
            catch
            {
                return null;
            }
        }

        private static string ReadString(JsonElement element, string name)
        {
            if (!element.TryGetProperty(name, out var value))
            {
                return string.Empty;
            }

            return value.ValueKind switch
            {
                JsonValueKind.String => value.GetString() ?? string.Empty,
                JsonValueKind.Object => value.TryGetProperty("value", out var inner) ? inner.GetString() ?? string.Empty : string.Empty,
                _ => string.Empty
            };
        }

        private static int ReadYear(string date)
        {
            var match = Regex.Match(date ?? string.Empty, @"\d{4}");

            return match.Success && int.TryParse(match.Value, out var year) ? year : 0;
        }
    }
}
