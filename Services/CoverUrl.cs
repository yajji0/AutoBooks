namespace AutoBooks.Services
{
    // Cover image URL helpers (Step 4): https only, small in lists, large on details.
    public static class CoverUrl
    {
        public static string Https(string? url)
        {
            if (string.IsNullOrWhiteSpace(url)) return string.Empty;
            var u = url.Trim();
            if (u.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
                return "https://" + u.Substring(7);
            return u;
        }

        // Open Library: -S (small), -M (medium), -L (large). Google Books: zoom=1/0.
        public static string ForList(string? url) => Size(url, "M");
        public static string ForDetail(string? url) => Size(url, "L");

        private static string Size(string? url, string size)
        {
            var u = Https(url);
            if (u.Length == 0) return u;
            try
            {
                if (u.Contains("covers.openlibrary.org", StringComparison.OrdinalIgnoreCase))
                {
                    // ...-S.jpg / -M.jpg / -L.jpg -> replace suffix letter before .jpg
                    var q = u.IndexOf('?');
                    var path = q >= 0 ? u.Substring(0, q) : u;
                    var rest = q >= 0 ? u.Substring(q) : "";
                    foreach (var s in new[] { "-S", "-M", "-L" })
                    {
                        if (path.Contains(s + ".jpg", StringComparison.OrdinalIgnoreCase)
                            || path.Contains(s + ".png", StringComparison.OrdinalIgnoreCase))
                        {
                            path = path.Replace(s + ".jpg", "-" + size + ".jpg")
                                       .Replace(s + ".png", "-" + size + ".png");
                            break;
                        }
                    }
                    return path + rest;
                }
                if (u.Contains("googleusercontent.com", StringComparison.OrdinalIgnoreCase)
                    || u.Contains("books.google.", StringComparison.OrdinalIgnoreCase))
                {
                    var zoom = size == "L" ? "zoom=0" : "zoom=1";
                    if (u.Contains("zoom=", StringComparison.OrdinalIgnoreCase))
                    {
                        // replace zoom value
                        var i = u.IndexOf("zoom=", StringComparison.OrdinalIgnoreCase);
                        var end = u.IndexOf('&', i);
                        return end < 0 ? u.Substring(0, i) + zoom : u.Substring(0, i) + zoom + u.Substring(end);
                    }
                    return u + (u.Contains('?') ? "&" : "?") + zoom;
                }
            }
            catch { }
            return u;
        }
    }

    public static class SearchLimits
    {
        public const int MaxText = 100;
        public const int MaxPage = 10000;
        public const int MaxPageSize = 100;

        public static string Cap(string? value)
        {
            var v = (value ?? "").Trim();
            return v.Length <= MaxText ? v : v.Substring(0, MaxText);
        }
        public static int CapPage(int page) => page < 1 ? 1 : Math.Min(page, MaxPage);
        public static int CapPageSize(int size) => size < 1 ? 25 : Math.Min(size, MaxPageSize);
    }
}
