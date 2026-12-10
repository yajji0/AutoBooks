using AutoBooks.Models;
using MongoDB.Driver;

namespace AutoBooks.Services
{
    // Issues one-time tokens for mutating forms and marks each token used once.
    // A repeat POST with the same token does not run the action again.
    public class FormTokenService
    {
        private readonly IMongoCollection<FormToken> _tokens;

        public FormTokenService(IMongoDatabase database)
        {
            _tokens = database.GetCollection<FormToken>("formTokens");
        }

        public async Task<string> IssueAsync()
        {
            var token = Guid.NewGuid().ToString("N");
            await _tokens.InsertOneAsync(new FormToken
            {
                Id = token,
                ExpiresAt = DateTime.UtcNow.AddHours(1)
            });
            return token;
        }

        // True when the token was fresh and is now consumed. False on reuse or unknown token.
        public async Task<bool> TryConsumeAsync(string? token)
        {
            if (string.IsNullOrWhiteSpace(token)) return false;
            var filter = Builders<FormToken>.Filter.Eq(t => t.Id, token);
            var result = await _tokens.DeleteOneAsync(filter);
            return result.DeletedCount == 1;
        }

        public async Task EnsureIndexAsync()
        {
            var options = new CreateIndexOptions { ExpireAfter = TimeSpan.Zero };
            var model = new CreateIndexModel<FormToken>(
                Builders<FormToken>.IndexKeys.Ascending(t => t.ExpiresAt), options);
            await _tokens.Indexes.CreateOneAsync(model);
        }
    }
}
