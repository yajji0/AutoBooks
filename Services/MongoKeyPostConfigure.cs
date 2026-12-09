using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.Extensions.Options;

namespace AutoBooks.Services;

public sealed class MongoKeyPostConfigure : IPostConfigureOptions<Microsoft.AspNetCore.DataProtection.KeyManagement.KeyManagementOptions>
{
    private readonly IXmlRepository _repo;
    public MongoKeyPostConfigure(IXmlRepository repo) => _repo = repo;
    public void PostConfigure(string? name, Microsoft.AspNetCore.DataProtection.KeyManagement.KeyManagementOptions options)
    {
        options.XmlRepository = _repo;
    }
}
