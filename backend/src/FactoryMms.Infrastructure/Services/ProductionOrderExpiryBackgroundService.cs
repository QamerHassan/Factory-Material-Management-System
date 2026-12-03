using System;
using System.Threading;
using System.Threading.Tasks;
using FactoryMms.Application.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace FactoryMms.Infrastructure.Services;

public class ProductionOrderExpiryBackgroundService : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly IConfiguration _configuration;
    private readonly ILogger<ProductionOrderExpiryBackgroundService> _logger;

    public ProductionOrderExpiryBackgroundService(
        IServiceProvider serviceProvider,
        IConfiguration configuration,
        ILogger<ProductionOrderExpiryBackgroundService> logger)
    {
        _serviceProvider = serviceProvider;
        _configuration = configuration;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("ProductionOrderExpiryBackgroundService is starting.");

        var intervalMinutes = _configuration.GetValue<int>("ProductionOrders:CheckIntervalMinutes", 15);
        if (intervalMinutes <= 0) intervalMinutes = 15;

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _serviceProvider.CreateScope();
                var orderService = scope.ServiceProvider.GetRequiredService<IProductionOrderService>();
                var expiredCount = await orderService.ExpireStaleApprovedOrdersAsync(cancellationToken: stoppingToken);
                if (expiredCount > 0)
                {
                    _logger.LogInformation("ProductionOrderExpiryBackgroundService expired {Count} stale approved production orders.", expiredCount);
                }
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "Error occurred while sweeping stale approved production orders.");
            }

            try
            {
                await Task.Delay(TimeSpan.FromMinutes(intervalMinutes), stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }

        _logger.LogInformation("ProductionOrderExpiryBackgroundService has stopped.");
    }
}
