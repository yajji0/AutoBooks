using AutoBooks.Data;
using AutoBooks.Services;
using Microsoft.AspNetCore.Authentication.Cookies;
using MongoDB.Driver;

var builder = WebApplication.CreateBuilder(args);

// Add MVC controllers and Razor views.
builder.Services.AddControllersWithViews(options =>
{
    options.ModelBinderProviders.Insert(0, new ObjectIdModelBinderProvider());
});

// Sign patrons and librarians in with a cookie backed by the users collection.
builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/Login";
    });

// Read MongoDB settings from appsettings.Development.json.
var mongoConnectionString =
    builder.Configuration["MongoDb:ConnectionString"]
    ?? throw new InvalidOperationException(
        "MongoDb:ConnectionString is missing from configuration.");

var mongoDatabaseName =
    builder.Configuration["MongoDb:DatabaseName"]
    ?? throw new InvalidOperationException(
        "MongoDb:DatabaseName is missing from configuration.");

// Register one shared MongoDB client and the AutoBooksLMS database.
builder.Services.AddSingleton<IMongoClient>(
    _ => new MongoClient(mongoConnectionString));

builder.Services.AddSingleton<IMongoDatabase>(serviceProvider =>
{
    var client = serviceProvider.GetRequiredService<IMongoClient>();
    return client.GetDatabase(mongoDatabaseName);
});

builder.Services.AddSingleton<MongoDBContext>();
builder.Services.AddHttpClient<LocationService>();
builder.Services.AddScoped<InventoryService>();

var app = builder.Build();

// Configure the HTTP request pipeline.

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
