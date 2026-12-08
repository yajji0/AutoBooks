using AutoBooks.Data;
using AutoBooks.Models;
using AutoBooks.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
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

                if (staff is null || !string.Equals(staff.Status, "active", StringComparison.OrdinalIgnoreCase))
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
app.UseAuthorization();
app.MapStaticAssets();
app.MapControllerRoute(
    name: "Home Page",
    pattern: "{controller=Discover}/{action=Index}/{id?}")
    .WithStaticAssets();
app.Run();

static async Task RejectAsync(CookieValidatePrincipalContext context)
{
    context.RejectPrincipal();
    await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
}
