using AutoBooks.Models;
using MongoDB.Bson;
using MongoDB.Driver;

namespace AutoBooks.Services;

public static class InventoryAvailability
{
    public const string All = "all";
    public const string OnShelf = "onshelf";
    public const string Low = "low";
    public const string Out = "out";
    public const string OnLoan = "onloan";

    public static string Normalize(string? value) => value?.Trim().ToLowerInvariant() switch
    {
        OnShelf => OnShelf,
        Low => Low,
        Out => Out,
        OnLoan => OnLoan,
        _ => All
    };

    public static bool Matches(string? availability, int availableCount, int onLoanCount, int minimumStockLevel)
    {
        return Normalize(availability) switch
        {
            OnShelf => availableCount > 0,
            Low => availableCount > 0 && availableCount <= minimumStockLevel,
            Out => availableCount == 0,
            OnLoan => onLoanCount > 0,
            _ => true
        };
    }

    public static FilterDefinition<Inventory> FilterFor(string? availability)
    {
        return Normalize(availability) switch
        {
            OnShelf => Builders<Inventory>.Filter.Gt(i => i.AvailableCount, 0),
            Low => new BsonDocumentFilterDefinition<Inventory>(new BsonDocument("$expr", new BsonDocument("$and", new BsonArray
            {
                new BsonDocument("$gt", new BsonArray { "$availableCount", 0 }),
                new BsonDocument("$lte", new BsonArray { "$availableCount", "$minimumStockLevel" })
            }))),
            Out => Builders<Inventory>.Filter.Eq(i => i.AvailableCount, 0),
            OnLoan => Builders<Inventory>.Filter.Gt(i => i.OnLoanCount, 0),
            _ => FilterDefinition<Inventory>.Empty
        };
    }
}
