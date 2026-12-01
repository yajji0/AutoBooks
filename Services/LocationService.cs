using AutoBooks.Models;
using AutoBooks.Data;
using MongoDB.Bson;
using MongoDB.Driver;

namespace AutoBooks.Services
{
    public class LocationService
    {
        private readonly MongoDBContext _db;

        public LocationService(MongoDBContext db)
        {
            _db = db;
        }
    }



}
