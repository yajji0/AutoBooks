using AutoBooks.Data;
using AutoBooks.Models;
using AutoBooks.ViewModels.Admin;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Bson;
using MongoDB.Driver;

namespace AutoBooks.Controllers.Admin
{
    public class DeliveriesController : AdminControllerBase
    {
        public DeliveriesController(MongoDBContext db) : base(db)
        {
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var branch = await CurrentBranchAsync();
            var branchId = branch?.Id ?? ObjectId.Empty;

            var deliveries = await Db.Deliveries
                .Find(d => d.BranchId == branchId)
                .SortByDescending(d => d.ReceivedAt)
                .ToListAsync();

            var staffIds = deliveries.Select(d => d.ReceivedByUserId).Distinct().ToList();
            var staff = await Db.Users.Find(Builders<ApplicationUser>.Filter.In(u => u.Id, staffIds)).ToListAsync();
            var staffLookup = staff.ToDictionary(s => s.Id);

            return View(new DeliveryListViewModel
            {
                BranchName = branch?.Name ?? string.Empty,
                Deliveries = deliveries.Select(d => new DeliveryRowViewModel
                {
                    Id = d.Id,
                    Reference = d.DeliveryReference,
                    Source = d.Source,
                    Status = d.Status,
                    ReceivedByName = staffLookup.GetValueOrDefault(d.ReceivedByUserId)?.FullName ?? string.Empty,
                    TitleCount = d.Items.Count,
                    TotalCopies = d.Items.Sum(i => i.Quantity),
                    Notes = d.Notes,
                    ReceivedAt = d.ReceivedAt
                }).ToList()
            });
        }

        [HttpGet]
        public async Task<IActionResult> Details(string id)
        {
            if (!ObjectId.TryParse(id, out var deliveryId))
            {
                return NotFound();
            }

            var delivery = await Db.Deliveries.Find(d => d.Id == deliveryId).FirstOrDefaultAsync();

            if (delivery is null)
            {
                return NotFound();
            }

            var bookIds = delivery.Items.Select(i => i.BookId).Distinct().ToList();
            var books = await Db.Books.Find(Builders<Book>.Filter.In(b => b.Id, bookIds)).ToListAsync();
            var bookLookup = books.ToDictionary(b => b.Id);

            var branch = await Db.Branches.Find(b => b.Id == delivery.BranchId).FirstOrDefaultAsync();
            var staff = await Db.Users.Find(u => u.Id == delivery.ReceivedByUserId).FirstOrDefaultAsync();

            return View(new DeliveryDetailViewModel
            {
                Id = delivery.Id,
                Reference = delivery.DeliveryReference,
                Source = delivery.Source,
                Status = delivery.Status,
                ReceivedByName = staff?.FullName ?? string.Empty,
                BranchName = branch?.Name ?? string.Empty,
                Notes = delivery.Notes,
                ReceivedAt = delivery.ReceivedAt,
                Items = delivery.Items.Select(i => new DeliveryItemRowViewModel
                {
                    BookId = i.BookId,
                    Title = bookLookup.GetValueOrDefault(i.BookId)?.Title ?? string.Empty,
                    Isbn13 = bookLookup.GetValueOrDefault(i.BookId)?.Isbn13 ?? string.Empty,
                    Quantity = i.Quantity,
                    ShelfLocation = i.ShelfLocation
                }).ToList()
            });
        }
    }
}
