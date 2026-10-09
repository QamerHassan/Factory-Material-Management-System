using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FactoryMms.Application.Interfaces;
using FactoryMms.Domain.Entities;
using FactoryMms.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace FactoryMms.Infrastructure.Services;

/// <summary>
/// Idempotent background job that sweeps for expired material batches using FOR UPDATE SKIP LOCKED,
/// transitions them to EXPIRED status without automatically writing off stock,
/// and dispatches expiry warnings to managers for batches expiring in 7, 3, and 1 days.
/// </summary>
public class BatchExpiryBackgroundService : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly IConfiguration _configuration;
    private readonly ILogger<BatchExpiryBackgroundService> _logger;

    public BatchExpiryBackgroundService(
        IServiceProvider serviceProvider,
        IConfiguration configuration,
        ILogger<BatchExpiryBackgroundService> logger)
    {
        _serviceProvider = serviceProvider;
        _configuration = configuration;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("BatchExpiryBackgroundService is starting.");

        var intervalMinutes = _configuration.GetValue<int>("BatchExpiry:CheckIntervalMinutes", 60);
        if (intervalMinutes <= 0) intervalMinutes = 60;

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProcessBatchExpiryAsync(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "Error occurred while executing BatchExpiryBackgroundService sweep.");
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

        _logger.LogInformation("BatchExpiryBackgroundService has stopped.");
    }

    public async Task ProcessBatchExpiryAsync(CancellationToken cancellationToken = default)
    {
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var reservationService = scope.ServiceProvider.GetRequiredService<IBatchReservationService>();

        var now = DateTime.UtcNow;

        // Fetch managers once for all notifications
        var managers = await db.Users
            .Include(u => u.Roles)
            .Where(u => u.IsActive && u.Roles.Any(r => r.Name == "MANAGER"))
            .ToListAsync(cancellationToken);

        // 1. Sweep for already expired batches using FOR UPDATE SKIP LOCKED
        var expiredBatchIds = await db.MaterialBatches
            .FromSqlInterpolated($"SELECT * FROM material_batches WHERE status = 'AVAILABLE' AND expiry_date IS NOT NULL AND expiry_date <= {now} FOR UPDATE SKIP LOCKED")
            .Select(b => b.Id)
            .ToListAsync(cancellationToken);

        if (expiredBatchIds.Count > 0)
        {
            _logger.LogInformation("Found {Count} expired batches to process.", expiredBatchIds.Count);

            foreach (var batchId in expiredBatchIds)
            {
                var batch = await db.MaterialBatches
                    .Include(b => b.Material)
                    .Include(b => b.StockRows)
                    .FirstOrDefaultAsync(b => b.Id == batchId, cancellationToken);

                if (batch == null || batch.Status != "AVAILABLE")
                {
                    continue;
                }

                batch.Status = "EXPIRED";
                batch.UpdatedAt = now;

                // Log audit trail
                db.AuditLogs.Add(new AuditLog
                {
                    Id = Guid.NewGuid(),
                    UserId = null, // System-triggered
                    Action = "BATCH_EXPIRED",
                    EntityName = "MaterialBatch",
                    EntityId = batch.Id,
                    OldValues = "{\"status\":\"AVAILABLE\"}",
                    NewValues = "{\"status\":\"EXPIRED\"}",
                    CreatedAt = now
                });

                var currentQty = batch.StockRows.Sum(s => s.Quantity);

                // Notify managers of batch expiry
                foreach (var mgr in managers)
                {
                    db.Notifications.Add(new Notification
                    {
                        Id = Guid.NewGuid(),
                        UserId = mgr.Id,
                        Title = "Batch Expired in Stock",
                        Message = $"Batch {batch.BatchNo} for '{batch.Material?.Name}' has expired (Expiry: {batch.ExpiryDate:yyyy-MM-dd}). Stock remaining: {currentQty:F3}. Batch status changed to EXPIRED (stock not written off).",
                        NotificationType = "BATCH_EXPIRED",
                        IsRead = false,
                        CreatedAt = now
                    });
                }

                // Phase B2: Release active allocations for this expired batch and revert any affected READY_FOR_GATE requests
                var affectedReqIds = await reservationService.ReleaseAllocationsForBatchAsync(batch.Id, "BATCH_EXPIRED", cancellationToken);
                if (affectedReqIds.Count > 0)
                {
                    foreach (var mgr in managers)
                    {
                        db.Notifications.Add(new Notification
                        {
                            Id = Guid.NewGuid(),
                            UserId = mgr.Id,
                            Title = "Ready-For-Gate Request Reverted - Batch Expired",
                            Message = $"{affectedReqIds.Count} request(s) reverted to PENDING_APPROVAL because allocated batch {batch.BatchNo} expired.",
                            NotificationType = "REQUEST_REVERTED_BATCH_EXPIRED",
                            IsRead = false,
                            CreatedAt = now
                        });
                    }
                }
            }
        }

        // 2. Generate 7, 3, and 1 day expiration warning notifications (idempotent)
        int[] warningDays = [7, 3, 1];
        foreach (var daysAhead in warningDays)
        {
            var targetDate = now.Date.AddDays(daysAhead);
            var nextDate = targetDate.AddDays(1);

            var expiringBatches = await db.MaterialBatches
                .Include(b => b.Material)
                .Include(b => b.StockRows)
                .Where(b => (b.Status == "AVAILABLE" || b.Status == "LEGACY") &&
                            b.ExpiryDate != null &&
                            b.ExpiryDate.Value >= targetDate &&
                            b.ExpiryDate.Value < nextDate)
                .ToListAsync(cancellationToken);

            foreach (var batch in expiringBatches)
            {
                var stockQty = batch.StockRows.Sum(s => s.Quantity);
                if (stockQty <= 0) continue;

                var alertTag = $"EXPIRY_ALERT_{daysAhead}D_{batch.Id}_{now:yyyyMMdd}";
                var alreadySent = await db.Notifications
                    .AnyAsync(n => n.NotificationType == "BATCH_EXPIRING_ALERT" &&
                                   n.Message.Contains(alertTag), cancellationToken);

                if (!alreadySent)
                {
                    foreach (var mgr in managers)
                    {
                        db.Notifications.Add(new Notification
                        {
                            Id = Guid.NewGuid(),
                            UserId = mgr.Id,
                            Title = $"Batch Expiring in {daysAhead} Day{(daysAhead == 1 ? "" : "s")}",
                            Message = $"Batch {batch.BatchNo} for '{batch.Material?.Name}' will expire on {batch.ExpiryDate:yyyy-MM-dd} ({daysAhead} days remaining). Available stock: {stockQty:F3}. [{alertTag}]",
                            NotificationType = "BATCH_EXPIRING_ALERT",
                            IsRead = false,
                            CreatedAt = now
                        });
                    }
                }
            }
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}
