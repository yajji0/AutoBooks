using AutoBooks.Data;

namespace AutoBooks.Services
{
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
                    var count = await OverdueMarker.MarkAsync(db, stoppingToken);
                    if (count > 0) _logger.LogInformation("Marked {Count} loans as overdue.", count);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Overdue marker run failed.");
                }
                await Task.Delay(TimeSpan.FromHours(24), stoppingToken);
            }
        }
    }
}
