using AutoBooks.Data;
using AutoBooks.Models;
using AutoBooks.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using MongoDB.Bson;
using MongoDB.Bson.Serialization.Conventions;
using MongoDB.Driver;
using System.Security.Claims;

ConventionRegistry.Register(
    "IgnoreExtraElements",
    new ConventionPack { new IgnoreExtraElementsConvention(true) },
    _ => true);

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews(options =>
{
    options.ModelBinderProviders.Insert(0, new ObjectIdModelBinderProvider());
});

builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/Login";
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

                if (staff is null || !string.Equals(staff.Status, "Active", StringComparison.OrdinalIgnoreCase))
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

var mongoConnectionString =
    builder.Configuration["MongoDb:ConnectionString"]
    ?? throw new InvalidOperationException(
        "MongoDb:ConnectionString is missing from configuration.");

var mongoDatabaseName =
    builder.Configuration["MongoDb:DatabaseName"]
    ?? throw new InvalidOperationException(
        "MongoDb:DatabaseName is missing from configuration.");

builder.Services.AddSingleton<IMongoClient>(
    _ => new MongoClient(mongoConnectionString));

builder.Services.AddSingleton<IMongoDatabase>(serviceProvider =>
{
    var client = serviceProvider.GetRequiredService<IMongoClient>();
    return client.GetDatabase(mongoDatabaseName);
});

builder.Services.AddSingleton<MongoDBContext>();
builder.Services.AddScoped<InventoryService>();
builder.Services.AddScoped<BookLookupService>();
builder.Services.AddHostedService<OverdueMarkerService>();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<MongoDBContext>();
    await SeedData.EnsureSeededAsync(db);
    await SeedData.EnsureAuditSeededAsync(db);
}

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();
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
            || path.StartsWith("/favicon", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("/AutoBooks.styles.css", StringComparison.OrdinalIgnoreCase);

        if (!allowed)
        {
            context.Response.Redirect("/Account/ChangePassword");
            return;
        }
    }

    await next();
});

app.UseAuthorization();
app.MapStaticAssets();
app.MapControllerRoute(
    name: "Home Page",
    pattern: "{controller=Discover}/{action=Index}/{id?}")
    .WithStaticAssets();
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
                .Set(u => u.UpdatedAt, DateTime.UtcNow));

        Console.WriteLine($"Temporary password for {admin.Email}: {password}");
        Console.WriteLine("The account must change it at the next sign-in.");
    }

    return;
}

app.Run();

static async Task RejectAsync(CookieValidatePrincipalContext context)
{
    context.RejectPrincipal();
    await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
}
