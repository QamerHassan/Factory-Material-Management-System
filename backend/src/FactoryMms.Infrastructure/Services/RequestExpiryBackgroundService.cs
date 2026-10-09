using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FactoryMms.Application.DTOs.Requests;
using FactoryMms.Application.Interfaces;
using FactoryMms.Domain.Entities;
using FactoryMms.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace FactoryMms.Infrastructure.Services;

public class RequestExpiryBackgroundService : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly IConfiguration _configuration;
    private readonly ILogger<RequestExpiryBackgroundService> _logger;

    public RequestExpiryBackgroundService(
        IServiceProvider serviceProvider,
        IConfiguration configuration,
        ILogger<RequestExpiryBackgroundService> logger)
    {
        _serviceProvider = serviceProvider;
        _configuration = configuration;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("RequestExpiryBackgroundService is starting.");

        var intervalMinutes = _configuration.GetValue<int>("RequestExpiry:CheckIntervalMinutes", 15);
        if (intervalMinutes <= 0) intervalMinutes = 15;

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ExpireStaleRequestsAsync(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "Error occurred while executing RequestExpiryBackgroundService sweep.");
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

        _logger.LogInformation("RequestExpiryBackgroundService has stopped.");
    }

    public async Task ExpireStaleRequestsAsync(CancellationToken cancellationToken = default)
    {
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var reservationService = scope.ServiceProvider.GetRequiredService<IBatchReservationService>();

        var now = DateTime.UtcNow;

        // Use row-level locking with SKIP LOCKED for safe concurrent worker execution
        var expiredRequestIds = await db.MaterialRequests
            .FromSqlInterpolated($"SELECT * FROM material_requests WHERE status = 'READY_FOR_GATE' AND expires_at <= {now} FOR UPDATE SKIP LOCKED")
            .Select(r => r.Id)
            .ToListAsync(cancellationToken);

        if (expiredRequestIds.Count == 0)
        {
            return;
        }

        _logger.LogInformation("Found {Count} expired READY_FOR_GATE requests to process.", expiredRequestIds.Count);

        foreach (var reqId in expiredRequestIds)
        {
            var req = await db.MaterialRequests
                .Include(r => r.QrCode)
                .Include(r => r.RequestedByNavigation)
                .FirstOrDefaultAsync(r => r.Id == reqId, cancellationToken);

            if (req == null || req.Status != RequestStatus.ReadyForGate)
            {
                continue;
            }

            var previousStatus = req.Status;
            req.Status = RequestStatus.Expired;
            req.UpdatedAt = now;
            req.RowVersion++;

            // Release active batch allocations on request expiry
            await reservationService.ReleaseAllocationsForRequestAsync(req.Id, "REQUEST_EXPIRED", cancellationToken);

            // Record status history
            db.RequestStatusHistories.Add(new RequestStatusHistory
            {
                Id = Guid.NewGuid(),
                RequestId = req.Id,
                FromStatus = previousStatus,
                ToStatus = RequestStatus.Expired,
                ChangedBy = null, // System-triggered
                Comment = "Request expired after ready-for-gate TTL elapsed.",
                ChangedAt = now
            });

            // Deactivate QR code
            if (req.QrCode != null)
            {
                req.QrCode.IsActive = false;
            }

            // Audit log
            db.AuditLogs.Add(new AuditLog
            {
                Id = Guid.NewGuid(),
                UserId = null,
                Action = "REQUEST_EXPIRED",
                EntityName = "MaterialRequest",
                EntityId = req.Id,
                NewValues = System.Text.Json.JsonSerializer.Serialize(new { reason = $"Request {req.RequestNo} expired automatically after ReadyForGate TTL." }),
                CreatedAt = now
            });

            // Notify requester
            db.Notifications.Add(new Notification
            {
                Id = Guid.NewGuid(),
                UserId = req.RequestedBy,
                Title = "Material Request Expired",
                Message = $"Request {req.RequestNo} has expired and can no longer be processed at the gate. You may resubmit if needed.",
                NotificationType = "REQUEST_EXPIRED",
                IsRead = false,
                CreatedAt = now
            });
        }

        await db.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("Successfully expired {Count} requests.", expiredRequestIds.Count);
    }
}
