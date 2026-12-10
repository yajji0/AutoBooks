using AutoBooks.Data;
using AutoBooks.Models;
using AutoBooks.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using MongoDB.Bson;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.AspNetCore.RateLimiting;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.DataProtection;
using System.Security.Cryptography;
using System.Text;
using MongoDB.Bson.Serialization.Conventions;
using MongoDB.Driver;
using System.Security.Claims;

ConventionRegistry.Register(
    "IgnoreExtraElements",
    new ConventionPack { new IgnoreExtraElementsConvention(true) },
    _ => true);

var builder = WebApplication.CreateBuilder(args);

// Vercel sends traffic to port 80 unless PORT is set. Locally, keep the usual URLs.
var port = Environment.GetEnvironmentVariable("PORT");
if (!string.IsNullOrWhiteSpace(port))
{
    builder.WebHost.UseUrls($"http://0.0.0.0:{port}");
}

builder.Services.AddControllersWithViews(options =>
{
    options.ModelBinderProviders.Insert(0, new ObjectIdModelBinderProvider());

    // Optional text boxes (cover, shelf, publisher, description) must not be treated as required.
    // Without this, an empty optional field silently makes ModelState invalid and the save fails.
    options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
});

builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/Login";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        options.ExpireTimeSpan = TimeSpan.FromHours(8);

        // The role and the active status can change while someone is signed in.
        // Re-read the staff row on each request so a demoted or blocked account stops working.
        options.Events = new CookieAuthenticationEvents
        {
            OnValidatePrincipal = async context =>
            {
                var id = context.Principal?.FindFirst(ClaimTypes.NameIdentifier)?.Value;

                if (!ObjectId.TryParse(id, out var staffId))
                {
                    await RejectAsync(context);
                    return;
                }           

                var db = context.HttpContext.RequestServices.GetRequiredService<MongoDBContext>();
                var staff = await db.Users.Find(u => u.Id == staffId).FirstOrDefaultAsync();

                if (staff is null || staff.IsArchived || !string.Equals(staff.Status, "Active", StringComparison.OrdinalIgnoreCase))
                {
                    await RejectAsync(context);
                    return;
                }

                // A password reset or change gives the staff row a new stamp.
                // An old cookie then stops working.
                if (!SessionStamp.Matches(
                        staff.SessionStamp,
                        context.Principal!.FindFirst("session_stamp")?.Value))
                {
                    await RejectAsync(context);
                    return;
                }

                if (staff.Role != context.Principal!.FindFirst(ClaimTypes.Role)?.Value)
                {
                    var claims = new List<Claim>
                    {
                        new(ClaimTypes.NameIdentifier, staff.Id.ToString()),
                        new(ClaimTypes.Name, staff.FullName),
                        new(ClaimTypes.Email, staff.Email),
                        new(ClaimTypes.Role, staff.Role)
                    };

                    context.ReplacePrincipal(new ClaimsPrincipal(
                        new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme)));

                    context.ShouldRenew = true;
                }
            }
        };
    });

var mongoConnectionString = builder.Configuration["MongoDb:ConnectionString"];
if (string.IsNullOrWhiteSpace(mongoConnectionString))
{
    throw new InvalidOperationException(
        "MongoDb:ConnectionString is missing. Set MongoDb__ConnectionString in the environment (Vercel project settings or user secrets locally).");
}
var mongoDatabaseName = builder.Configuration["MongoDb:DatabaseName"];
if (string.IsNullOrWhiteSpace(mongoDatabaseName))
{
    throw new InvalidOperationException(
        "MongoDb:DatabaseName is missing. Set MongoDb__DatabaseName in the environment.");
}

builder.Services.AddSingleton<IMongoClient>(
    _ => new MongoClient(mongoConnectionString));

builder.Services.AddSingleton<IMongoDatabase>(serviceProvider =>
{
    var client = serviceProvider.GetRequiredService<IMongoClient>();
    return client.GetDatabase(mongoDatabaseName);
});

builder.Services.AddSingleton<MongoDBContext>();
builder.Services.AddScoped<FormTokenService>();
builder.Services.AddScoped<InventoryService>();
builder.Services.AddScoped<BookLookupService>();
builder.Services.AddDataProtection().SetApplicationName("AutoBooks");
builder.Services.AddSingleton<Microsoft.AspNetCore.DataProtection.Repositories.IXmlRepository>(sp =>
    new MongoDataProtectionRepository(() => sp.GetRequiredService<MongoDBContext>()));
builder.Services.AddSingleton<Microsoft.Extensions.Options.IPostConfigureOptions<Microsoft.AspNetCore.DataProtection.KeyManagement.KeyManagementOptions>, MongoKeyPostConfigure>();
builder.Services.AddResponseCompression(options =>
{
    options.EnableForHttps = true;
    options.MimeTypes = ResponseCompressionDefaults.MimeTypes.Where(m => m != "video/mp4" && m != "video/webm" && m != "video/quicktime");
});

// Rate limits (Step 5). Partition by client IP (forwarded IP is trusted above).
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, token) =>
    {
        var retryAfter = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var value) ? (int)value.TotalSeconds : 60;
        context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        context.HttpContext.Response.Headers.RetryAfter = retryAfter.ToString();
        context.HttpContext.Response.ContentType = "text/plain; charset=utf-8";
        await context.HttpContext.Response.WriteAsync("Too many searches. Please wait a few seconds.", token);
    };
    options.AddPolicy("discover-search", httpContext => RateLimitPartition.GetFixedWindowLimiter(
        PartitionKey(httpContext), _ => new FixedWindowRateLimiterOptions { PermitLimit = 30, Window = TimeSpan.FromMinutes(1) }));
    options.AddPolicy("staff-search", httpContext => RateLimitPartition.GetFixedWindowLimiter(
        PartitionKey(httpContext), _ => new FixedWindowRateLimiterOptions { PermitLimit = 60, Window = TimeSpan.FromMinutes(1) }));
    options.AddPolicy("isbn-lookup", httpContext => RateLimitPartition.GetFixedWindowLimiter(
        PartitionKey(httpContext), _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1) }));
});

static string PartitionKey(HttpContext httpContext)
    => httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
if (string.Equals(Environment.GetEnvironmentVariable("ENABLE_BACKGROUND_JOBS"), "true", StringComparison.OrdinalIgnoreCase))
{
    builder.Services.AddHostedService<OverdueMarkerService>();
}

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<MongoDBContext>();
    await SeedData.EnsureSeededAsync(db);
    if (!app.Environment.IsProduction())
    {
        await SeedData.EnsureAuditSeededAsync(db);
    }

    // On Vercel, create the first admin only from env vars. Never log passwords.
    if (app.Environment.IsProduction())
    {
        var adminEmail = Environment.GetEnvironmentVariable("ADMIN_EMAIL")?.Trim().ToLowerInvariant();
        var adminPassword = Environment.GetEnvironmentVariable("ADMIN_PASSWORD");
        if (!string.IsNullOrWhiteSpace(adminEmail) && !string.IsNullOrWhiteSpace(adminPassword))
        {
            var exists = await db.Users.Find(u => u.Email == adminEmail).AnyAsync();
            if (!exists)
            {
                var admin = new StaffUser
                {
                    FullName = "Administrator",
                    Email = adminEmail,
                    Role = StaffRoles.Admin,
                    Status = "Active",
                    MustChangePassword = true,
                    SessionStamp = Guid.NewGuid().ToString("N"),
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                };
                admin.PasswordHash = new PasswordHasher<StaffUser>().HashPassword(admin, adminPassword);
                await db.Users.InsertOneAsync(admin);
            }
        }
    }

    // formTokens TTL index (1 hour). Light one-off setup, not per request.
    try { await scope.ServiceProvider.GetRequiredService<FormTokenService>().EnsureIndexAsync(); } catch { }

    // Indexes run in the background so the first request is not blocked.
    _ = Task.Run(async () =>
    {
        try
        {
            await TryCreateIndexAsync(db.Users, new CreateIndexModel<StaffUser>(
                Builders<StaffUser>.IndexKeys.Ascending(u => u.Email), new CreateIndexOptions { Unique = true }));
            await TryCreateIndexAsync(db.Books, new CreateIndexModel<Book>(
                Builders<Book>.IndexKeys.Ascending(b => b.Isbn13)));
            await TryCreateIndexAsync(db.Loans, new CreateIndexModel<Loan>(
                Builders<Loan>.IndexKeys.Ascending(l => l.ReturnedAt)));

            // Old loans have no book title. Fill it while the book still exists.
            var loansMissingTitle = await db.Loans
                .Find(Builders<Loan>.Filter.Or(
                    Builders<Loan>.Filter.Eq(l => l.BookTitle, string.Empty),
                    Builders<Loan>.Filter.Exists(l => l.BookTitle, false)))
                .ToListAsync();
            foreach (var loan in loansMissingTitle)
            {
                var book = await db.Books.Find(b => b.Id == loan.BookId).FirstOrDefaultAsync();
                if (book is not null)
                {
                    await db.Loans.UpdateOneAsync(l => l.Id == loan.Id, Builders<Loan>.Update.Set(l => l.BookTitle, book.Title));
                }
            }

            // One spelling for borrower status: "active" or "blocked".
            var borrowers = await db.Borrowers.Find(_ => true).ToListAsync();
            foreach (var borrower in borrowers)
            {
                var status = BorrowerStatus.Normalize(borrower.Status);
                if (borrower.Status != status)
                {
                    await db.Borrowers.UpdateOneAsync(b => b.Id == borrower.Id, Builders<Borrower>.Update.Set(b => b.Status, status));
                }
            }

            if ((await BorrowerIdentity.FindDuplicatesAsync(db)).Count == 0)
            {
                await BorrowerIdentity.TryEnsureUniqueIndexAsync(db);
            }
            else
            {
                Console.WriteLine("Duplicate borrower student IDs found. Run: dotnet run -- borrowers-duplicates");
            }
        }
        catch { }
    });
}

// Vercel ends HTTPS in front of the app. Trust its forwarded headers first.
var forwardedOptions = new ForwardedHeadersOptions
{
    ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto,
    RequireHeaderSymmetry = false
};
forwardedOptions.KnownIPNetworks.Clear();
forwardedOptions.KnownProxies.Clear();
app.UseForwardedHeaders(forwardedOptions);

// Errors are handled OUTSIDE response compression. If an exception escapes while the
// compressed body is being written, the client would get a broken stream (Firefox:
// "Content Encoding Error") and the real error would stay hidden.
if (!app.Environment.IsDevelopment())
{
    if (!app.Environment.IsProduction())
    {
        app.UseHsts();
    }
    app.UseExceptionHandler(errorApp =>
    {
        errorApp.Run(async context =>
        {
            var error = context.Features.Get<Microsoft.AspNetCore.Diagnostics.IExceptionHandlerFeature>()?.Error;
            context.RequestServices.GetRequiredService<ILoggerFactory>()
                .CreateLogger("AutoBooks.Errors")
                .LogError(error, "Unhandled error on {Path}", context.Request.Path);

            if (context.Response.HasStarted)
            {
                return;
            }

            context.Response.Clear();
            context.Response.StatusCode = StatusCodes.Status500InternalServerError;
            context.Response.ContentType = "text/html; charset=utf-8";
            await context.Response.WriteAsync("<h1>Something went wrong</h1><p>Please try again.</p>");
        });
    });
}
else
{
    app.UseDeveloperExceptionPage();
}

app.UseResponseCompression();

// Basic safety headers. Shortcut: no Content-Security-Policy, because the views
// use inline styles; add one when the inline styles are moved to CSS files.
app.Use(async (context, next) =>
{
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["X-Frame-Options"] = "DENY";
    context.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    await next();
});

if (!app.Environment.IsProduction())
{
    app.UseHttpsRedirection();
}
app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();

// A staff member who was given a temporary password can only reach the
// change-password page until they set a new one.
app.Use(async (context, next) =>
{
    if (context.User.Identity?.IsAuthenticated == true &&
        context.User.HasClaim("must_change_password", "true"))
    {
        var path = context.Request.Path.Value ?? string.Empty;
        var allowed = path.StartsWith("/Account/ChangePassword", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("/Account/Logout", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("/Account/Login", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("/css", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("/js", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("/lib", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("/media", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("/favicon", StringComparison.OrdinalIgnoreCase);

        if (!allowed)
        {
            context.Response.Redirect("/Account/ChangePassword");
            return;
        }
    }

    await next();
});

app.UseAuthorization();

app.MapGet("/healthz", () => Results.Ok());
app.MapGet("/error", () => Results.Content("<h1>Something went wrong</h1><p>Please try again.</p>", "text/html"));
app.MapGet("/internal/mark-overdue", async (HttpContext context) =>
{
    var secret = Environment.GetEnvironmentVariable("CRON_SECRET");
    if (string.IsNullOrEmpty(secret)) return Results.NotFound();
    var header = context.Request.Headers.Authorization.ToString();
    var expected = "Bearer " + secret;
    var ok = header.Length == expected.Length && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(header), Encoding.UTF8.GetBytes(expected));
    if (!ok) return Results.Unauthorized();
    var db = context.RequestServices.GetRequiredService<MongoDBContext>();
    await OverdueMarker.MarkAsync(db);
    return Results.Ok();
});

// Versioned static assets (?v= from asp-append-version) can cache for a year;
// other static files revalidate so updates still show up.
app.Use(async (context, next) =>
{
    var path = context.Request.Path.Value ?? string.Empty;
    var isStatic = path.StartsWith("/css", StringComparison.OrdinalIgnoreCase)
        || path.StartsWith("/js", StringComparison.OrdinalIgnoreCase)
        || path.StartsWith("/media", StringComparison.OrdinalIgnoreCase)
        || path.StartsWith("/static", StringComparison.OrdinalIgnoreCase)
        || path.StartsWith("/lib", StringComparison.OrdinalIgnoreCase);
    if (isStatic && context.Request.Method == HttpMethods.Get)
    {
        context.Response.OnStarting(() =>
        {
            var hasVersion = !string.IsNullOrEmpty(context.Request.Query["v"]);
            context.Response.Headers.CacheControl = hasVersion
                ? "public, max-age=31536000, immutable"
                : "public, max-age=3600";
            return Task.CompletedTask;
        });
    }
    await next();
});

app.MapStaticAssets();
app.MapControllerRoute(
    name: "Home Page",
    pattern: "{controller=Discover}/{action=Index}/{id?}")
    .WithStaticAssets();

if (args.Length >= 1 && (args[0] == "borrowers-duplicates" || args[0] == "borrowers-merge"))
{
    var db = app.Services.GetRequiredService<MongoDBContext>();
    var groups = await BorrowerIdentity.FindDuplicatesAsync(db);

    if (args[0] == "borrowers-duplicates")
    {
        if (groups.Count == 0)
        {
            Console.WriteLine("No duplicate borrower student IDs.");
        }

        foreach (var group in groups)
        {
            Console.WriteLine($"Student ID {group.StudentId}: {group.Records.Count} records. Keep {group.Records[0].Id}");

            foreach (var borrower in group.Records)
            {
                Console.WriteLine($"  {borrower.Id} | {borrower.FullName} | contact: {borrower.Contact} | course: {borrower.Course} | created {borrower.CreatedAt:yyyy-MM-dd HH:mm}");
            }
        }

        return;
    }

    if (args.Length < 2 || args[1] != "--confirm")
    {
        Console.WriteLine("Add --confirm to merge. Run borrowers-duplicates first and check the list.");
        return;
    }

    foreach (var group in groups)
    {
        await BorrowerIdentity.MergeAsync(db, group, "System cleanup");
        Console.WriteLine($"Merged student ID {group.StudentId} ({group.Records.Count} records).");
    }

    var indexed = await BorrowerIdentity.TryEnsureUniqueIndexAsync(db);
    Console.WriteLine(indexed
        ? "The unique student ID index is in place."
        : "The unique index was not created. Check the MongoDB log.");

    return;
}

// Last-admin recovery for a forgotten password:
//   dotnet run -- reset-admin-password <email>
// Prints a new temporary password and forces a change at the next sign-in.
if (args.Length >= 2 && string.Equals(args[0], "reset-admin-password", StringComparison.OrdinalIgnoreCase))
{
    var email = args[1].Trim().ToLowerInvariant();
    var db = app.Services.GetRequiredService<MongoDBContext>();
    var admin = await db.Users
        .Find(u => u.Email == email && u.Role == StaffRoles.Admin)
        .FirstOrDefaultAsync();

    if (admin is null)
    {
        Console.WriteLine($"No admin account with email {email}.");
    }
    else
    {
        var hasher = new PasswordHasher<StaffUser>();
        var password = TemporaryPassword.Create();
        admin.PasswordHash = hasher.HashPassword(admin, password);

        await db.Users.UpdateOneAsync(
            u => u.Id == admin.Id,
            Builders<StaffUser>.Update
                .Set(u => u.PasswordHash, admin.PasswordHash)
                .Set(u => u.MustChangePassword, true)
                .Set(u => u.SessionStamp, Guid.NewGuid().ToString("N"))
                .Set(u => u.UpdatedAt, DateTime.UtcNow));

        Console.WriteLine($"Temporary password for {admin.Email}: {password}");
        Console.WriteLine("The account must change it at the next sign-in.");
    }

    return;
}

app.Run();

static async Task TryCreateIndexAsync<T>(IMongoCollection<T> collection, CreateIndexModel<T> index)
{
    try
    {
        await collection.Indexes.CreateOneAsync(index);
    }
    catch (MongoCommandException)
    {
        // The index already exists, or old duplicates block the unique one.
    }
}

static async Task RejectAsync(CookieValidatePrincipalContext context)
{
    context.RejectPrincipal();
    await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
}
