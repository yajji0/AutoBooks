using AutoBooks.Data;
using Microsoft.AspNetCore.DataProtection.Repositories;
using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;
using MongoDB.Driver;
using System.Xml.Linq;

namespace AutoBooks.Services;

// Stores Data Protection keys in MongoDB. Without this, a serverless cold start loses keys and logs everyone out.
public sealed class MongoDataProtectionRepository : IXmlRepository
{
    private readonly Func<MongoDBContext> _dbFactory;

    public MongoDataProtectionRepository(Func<MongoDBContext> dbFactory) => _dbFactory = dbFactory;

    public MongoDataProtectionRepository(MongoDBContext db) : this(() => db) { }

    private MongoDBContext Db => _dbFactory();

    public class KeyDoc
    {
        [BsonId] public ObjectId Id { get; set; }
        [BsonElement("friendlyName")] public string? FriendlyName { get; set; }
        [BsonElement("xml")] public string Xml { get; set; } = string.Empty;
    }

    public IReadOnlyCollection<XElement> GetAllElements()
    {
        var docs = Db.DataProtectionKeys.Find(_ => true).ToList();
        var list = new List<XElement>();
        foreach (var d in docs)
        {
            try { list.Add(XElement.Parse(d.Xml)); } catch { }
        }
        return list;
    }

    public void StoreElement(XElement element, string friendlyName)
    {
        var filter = Builders<KeyDoc>.Filter.Eq(d => d.Xml, element.ToString());
        var update = Builders<KeyDoc>.Update.Set(d => d.FriendlyName, friendlyName).Set(d => d.Xml, element.ToString());
        Db.DataProtectionKeys.UpdateOne(filter, update, new UpdateOptions { IsUpsert = true });
    }
}
