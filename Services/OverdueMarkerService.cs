using AutoBooks.Data;
using AutoBooks.Models;
using MongoDB.Driver;

namespace AutoBooks.Services
{
    // Marks active loans past their due date as "overdue". Runs once a day.
    public class OverdueMarkerService : BackgroundService
    {
        private readonly IServiceProvider _services;
        private readonly ILogger<OverdueMarkerService> _logger;

        public OverdueMarkerService(IServiceProvider services, ILogger<OverdueMarkerService> logger)
        {
            _services = services;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    using var scope = _services.CreateScope();
                    var db = scope.ServiceProvider.GetRequiredService<MongoDBContext>();
                    var now = DateTime.UtcNow;

                    var loans = await db.Loans.Find(l => l.ReturnedAt == null && l.Status != "overdue").ToListAsync(stoppingToken);
                    var overdueIds = loans
                        .Where(l => AsUtc(l.DueAt) < now)
                        .Select(l => l.Id)
                        .ToList();

                    if (overdueIds.Count > 0)
                    {
                        await db.Loans.UpdateManyAsync(
                            Builders<Loan>.Filter.In(l => l.Id, overdueIds),
                            Builders<Loan>.Update.Set(l => l.Status, "overdue"),
                            cancellationToken: stoppingToken);

                        _logger.LogInformation("Marked {Count} loans as overdue.", overdueIds.Count);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Overdue marker run failed.");
                }

                await Task.Delay(TimeSpan.FromHours(24), stoppingToken);
            }
        }

        private static DateTime AsUtc(DateTime value) =>
            value.Kind == DateTimeKind.Utc ? value : DateTime.SpecifyKind(value, DateTimeKind.Utc);
    }
}
