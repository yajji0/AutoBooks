using AutoBooks.Data;
using AutoBooks.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Bson;
using MongoDB.Driver;
using System.Security.Claims;

namespace AutoBooks.Controllers.Admin
{
    [Authorize(Roles = "librarian,admin")]
    public abstract class AdminControllerBase : Controller
    {
        protected readonly MongoDBContext Db;

        protected AdminControllerBase(MongoDBContext db)
        {
            Db = db;
        }

        protected async Task<ApplicationUser?> CurrentUserAsync()
        {
            var id = User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (!ObjectId.TryParse(id, out var userId))
            {
                return null;
            }

            return await Db.Users.Find(u => u.Id == userId).FirstOrDefaultAsync();
        }

        protected async Task<Branch?> CurrentBranchAsync()
        {
            var user = await CurrentUserAsync();

            if (user is null)
            {
                return null;
            }

            return await Db.Branches.Find(b => b.Id == user.HomeBranchId).FirstOrDefaultAsync();
        }

        protected static string FormatAddress(BranchAddress address)
        {
            return string.Join(", ", new[] { address.Street, address.District, address.City }
                .Where(part => !string.IsNullOrWhiteSpace(part)));
        }
    }
}
