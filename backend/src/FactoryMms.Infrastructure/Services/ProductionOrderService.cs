using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FactoryMms.Application.DTOs.Common;
using FactoryMms.Application.DTOs.ProductionOrders;
using FactoryMms.Application.Exceptions;
using FactoryMms.Application.Interfaces;
using FactoryMms.Domain.Entities;
using FactoryMms.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace FactoryMms.Infrastructure.Services;

public class ProductionOrderService : IProductionOrderService
{
    private readonly AppDbContext _db;
    private readonly IBatchReservationService _reservationService;
    private readonly IAuditLogService _auditLogService;
    private readonly IConfiguration _config;
    private readonly ILogger<ProductionOrderService> _logger;

    public ProductionOrderService(
        AppDbContext db,
        IBatchReservationService reservationService,
        IAuditLogService auditLogService,
        IConfiguration config,
        ILogger<ProductionOrderService> logger)
    {
        _db = db;
        _reservationService = reservationService;
        _auditLogService = auditLogService;
        _config = config;
        _logger = logger;
    }

    public async Task<PagedResult<ProductionOrderDto>> GetAllAsync(ProductionOrderFilterParams filter)
    {
        var query = _db.ProductionOrders
            .AsNoTracking()
            .Include(o => o.Recipe)
                .ThenInclude(r => r.Product)
            .Include(o => o.Recipe)
                .ThenInclude(r => r.OutputUnit)
            .Include(o => o.CreatedBy)
            .Include(o => o.ApprovedBy)
            .Include(o => o.StartedBy)
            .Include(o => o.Allocations)
                .ThenInclude(a => a.Material)
                    .ThenInclude(m => m.Unit)
            .Include(o => o.Allocations)
                .ThenInclude(a => a.Batch)
            .Include(o => o.Allocations)
                .ThenInclude(a => a.Location)
            .Include(o => o.StatusHistories)
                .ThenInclude(h => h.ChangedBy)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(filter.Status))
        {
            var statusUpper = filter.Status.Trim().ToUpperInvariant();
            query = query.Where(o => o.Status == statusUpper);
        }

        if (filter.RecipeId.HasValue)
        {
            query = query.Where(o => o.RecipeId == filter.RecipeId.Value);
        }

        if (filter.ProductId.HasValue)
        {
            query = query.Where(o => o.Recipe.ProductId == filter.ProductId.Value);
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var search = filter.Search.Trim().ToLowerInvariant();
            query = query.Where(o =>
                o.OrderNumber.ToLower().Contains(search) ||
                o.Recipe.Name.ToLower().Contains(search) ||
                o.Recipe.Product.Name.ToLower().Contains(search) ||
                o.Recipe.Product.MaterialCode.ToLower().Contains(search));
        }

        var total = await query.CountAsync();

        var page = Math.Max(1, filter.Page);
        var pageSize = Math.Clamp(filter.PageSize, 1, 100);

        var items = await query
            .OrderByDescending(o => o.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return new PagedResult<ProductionOrderDto>(
            items.Select(MapToDto).ToList(),
            total,
            page,
            pageSize);
    }

    public async Task<ProductionOrderDto> GetByIdAsync(Guid id)
    {
        var order = await _db.ProductionOrders
            .AsNoTracking()
            .Include(o => o.Recipe)
                .ThenInclude(r => r.Product)
            .Include(o => o.Recipe)
                .ThenInclude(r => r.OutputUnit)
            .Include(o => o.CreatedBy)
            .Include(o => o.ApprovedBy)
            .Include(o => o.StartedBy)
            .Include(o => o.Allocations)
                .ThenInclude(a => a.Material)
                    .ThenInclude(m => m.Unit)
            .Include(o => o.Allocations)
                .ThenInclude(a => a.Batch)
            .Include(o => o.Allocations)
                .ThenInclude(a => a.Location)
            .Include(o => o.StatusHistories)
                .ThenInclude(h => h.ChangedBy)
            .FirstOrDefaultAsync(o => o.Id == id)
            ?? throw new NotFoundException($"Production order '{id}' not found.");

        return MapToDto(order);
    }

    public async Task<ProductionOrderDto> CreateAsync(CreateProductionOrderDto dto, Guid userId)
    {
        if (dto.PlannedOutputQuantity <= 0)
            throw new ValidationException("Planned output quantity must be greater than zero.");

        var recipe = await _db.Recipes
            .Include(r => r.Product)
            .Include(r => r.OutputUnit)
            .FirstOrDefaultAsync(r => r.Id == dto.RecipeId)
            ?? throw new NotFoundException($"Recipe '{dto.RecipeId}' not found.");

        if (!string.Equals(recipe.Status, "ACTIVE", StringComparison.OrdinalIgnoreCase))
            throw new ValidationException($"Cannot create production order: Recipe '{recipe.Name}' is not ACTIVE (status: {recipe.Status}).");

        var orderNumber = await GenerateOrderNumberAsync();
        var now = DateTime.UtcNow;

        var order = new ProductionOrder
        {
            Id = Guid.NewGuid(),
            OrderNumber = orderNumber,
            RecipeId = recipe.Id,
            RecipeVersion = recipe.Version,
            PlannedOutputQuantity = dto.PlannedOutputQuantity,
            PlannedDate = dto.PlannedDate.Kind == DateTimeKind.Utc ? dto.PlannedDate : DateTime.SpecifyKind(dto.PlannedDate, DateTimeKind.Utc),
            Status = ProductionOrderStatus.Draft,
            CreatedById = userId,
            Remarks = dto.Remarks,
            CreatedAt = now,
            UpdatedAt = now
        };

        order.StatusHistories.Add(new ProductionOrderStatusHistory
        {
            Id = Guid.NewGuid(),
            ProductionOrderId = order.Id,
            FromStatus = "",
            ToStatus = ProductionOrderStatus.Draft,
            ChangedById = userId,
            ChangedAt = now,
            Remarks = "Draft created."
        });

        _db.ProductionOrders.Add(order);
        await _db.SaveChangesAsync();

        await _auditLogService.LogAsync("PRODUCTION_ORDER_CREATE", "ProductionOrder", order.Id,
            null, new { order.OrderNumber, order.RecipeId, order.PlannedOutputQuantity }, userId);

        return await GetByIdAsync(order.Id);
    }

    public async Task<ProductionOrderDto> SubmitAsync(Guid id, Guid userId, string? remarks = null)
    {
        var order = await _db.ProductionOrders
            .Include(o => o.Recipe)
            .FirstOrDefaultAsync(o => o.Id == id)
            ?? throw new NotFoundException($"Production order '{id}' not found.");

        if (order.Status != ProductionOrderStatus.Draft)
            throw new ValidationException($"Cannot submit order: Current status is '{order.Status}', expected '{ProductionOrderStatus.Draft}'.");

        if (!string.Equals(order.Recipe.Status, "ACTIVE", StringComparison.OrdinalIgnoreCase))
            throw new ValidationException($"Cannot submit order: Associated recipe '{order.Recipe.Name}' is no longer ACTIVE.");

        var now = DateTime.UtcNow;
        var oldStatus = order.Status;
        order.Status = ProductionOrderStatus.PendingApproval;
        order.UpdatedAt = now;

        _db.ProductionOrderStatusHistories.Add(new ProductionOrderStatusHistory
        {
            Id = Guid.NewGuid(),
            ProductionOrderId = order.Id,
            FromStatus = oldStatus,
            ToStatus = ProductionOrderStatus.PendingApproval,
            ChangedById = userId,
            ChangedAt = now,
            Remarks = remarks ?? "Submitted for manager approval."
        });

        // Notify Managers
        await NotifyRolesAsync(new[] { "MANAGER" },
            "PRODUCTION_ORDER_PENDING_APPROVAL",
            $"Production Order {order.OrderNumber} submitted for approval.");

        await _db.SaveChangesAsync();

        await _auditLogService.LogAsync("PRODUCTION_ORDER_SUBMIT", "ProductionOrder", order.Id,
            new { Status = oldStatus }, new { Status = order.Status }, userId);

        return await GetByIdAsync(order.Id);
    }

    public async Task<ProductionOrderDto> ApproveAsync(Guid id, Guid managerId, string? remarks = null)
    {
        var order = await _db.ProductionOrders
            .Include(o => o.Recipe)
            .FirstOrDefaultAsync(o => o.Id == id)
            ?? throw new NotFoundException($"Production order '{id}' not found.");

        if (order.Status != ProductionOrderStatus.PendingApproval)
            throw new ValidationException($"Cannot approve order: Current status is '{order.Status}', expected '{ProductionOrderStatus.PendingApproval}'.");

        // Server-side rule: Creator and approver must be different users
        if (order.CreatedById == managerId)
        {
            throw new ValidationException("Creator and approver must be different users. You cannot approve a production order you created.");
        }

        // FEFO Allocation and reservation
        var allocations = await _reservationService.AllocateFefoForProductionOrderAsync(order.Id, managerId);

        var now = DateTime.UtcNow;
        var oldStatus = order.Status;
        order.Status = ProductionOrderStatus.Approved;
        order.ApprovedById = managerId;
        order.ApprovedAt = now;
        if (!string.IsNullOrWhiteSpace(remarks)) order.Remarks = remarks;
        order.UpdatedAt = now;

        _db.ProductionOrderStatusHistories.Add(new ProductionOrderStatusHistory
        {
            Id = Guid.NewGuid(),
            ProductionOrderId = order.Id,
            FromStatus = oldStatus,
            ToStatus = ProductionOrderStatus.Approved,
            ChangedById = managerId,
            ChangedAt = now,
            Remarks = remarks ?? "Approved by manager; ingredients & packaging reserved FEFO."
        });

        // Notify Creator
        _db.Notifications.Add(new Notification
        {
            Id = Guid.NewGuid(),
            UserId = order.CreatedById,
            NotificationType = "PRODUCTION_ORDER_APPROVED",
            Title = "Production Order Approved",
            Message = $"Production Order {order.OrderNumber} has been approved with batches reserved.",
            CreatedAt = now
        });

        await _db.SaveChangesAsync();

        await _auditLogService.LogAsync("PRODUCTION_ORDER_APPROVE", "ProductionOrder", order.Id,
            new { Status = oldStatus }, new { Status = order.Status, AllocatedBatches = allocations.Count }, managerId);

        return await GetByIdAsync(order.Id);
    }

    public async Task<ProductionOrderDto> RejectAsync(Guid id, Guid managerId, string reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
            throw new ValidationException("Rejection reason is required.");

        var order = await _db.ProductionOrders
            .FirstOrDefaultAsync(o => o.Id == id)
            ?? throw new NotFoundException($"Production order '{id}' not found.");

        if (order.Status != ProductionOrderStatus.PendingApproval && order.Status != ProductionOrderStatus.Approved)
            throw new ValidationException($"Cannot reject order: Current status is '{order.Status}', expected PENDING_APPROVAL or APPROVED.");

        var oldStatus = order.Status;

        // If previously approved, release any active reservations idempotently
        if (oldStatus == ProductionOrderStatus.Approved)
        {
            await _reservationService.ReleaseAllocationsForProductionOrderAsync(order.Id, $"Order rejected by manager: {reason}");
        }

        var now = DateTime.UtcNow;
        order.Status = ProductionOrderStatus.Rejected;
        order.RejectedAt = now;
        order.UpdatedAt = now;

        _db.ProductionOrderStatusHistories.Add(new ProductionOrderStatusHistory
        {
            Id = Guid.NewGuid(),
            ProductionOrderId = order.Id,
            FromStatus = oldStatus,
            ToStatus = ProductionOrderStatus.Rejected,
            ChangedById = managerId,
            ChangedAt = now,
            Remarks = reason
        });

        // Notify Creator
        _db.Notifications.Add(new Notification
        {
            Id = Guid.NewGuid(),
            UserId = order.CreatedById,
            NotificationType = "PRODUCTION_ORDER_REJECTED",
            Title = "Production Order Rejected",
            Message = $"Production Order {order.OrderNumber} was rejected: {reason}",
            CreatedAt = now
        });

        await _db.SaveChangesAsync();

        await _auditLogService.LogAsync("PRODUCTION_ORDER_REJECT", "ProductionOrder", order.Id,
            new { Status = oldStatus }, new { Status = order.Status, Reason = reason }, managerId);

        return await GetByIdAsync(order.Id);
    }

    public async Task<ProductionOrderDto> CancelAsync(Guid id, Guid userId, string reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
            throw new ValidationException("Cancellation reason is required.");

        var order = await _db.ProductionOrders
            .FirstOrDefaultAsync(o => o.Id == id)
            ?? throw new NotFoundException($"Production order '{id}' not found.");

        if (order.Status != ProductionOrderStatus.Draft &&
            order.Status != ProductionOrderStatus.PendingApproval &&
            order.Status != ProductionOrderStatus.Approved)
        {
            throw new ValidationException($"Cannot cancel order: Current status is '{order.Status}'. Only DRAFT, PENDING_APPROVAL, or APPROVED orders can be cancelled.");
        }

        var oldStatus = order.Status;

        // If previously approved, release any active reservations idempotently
        if (oldStatus == ProductionOrderStatus.Approved)
        {
            await _reservationService.ReleaseAllocationsForProductionOrderAsync(order.Id, $"Order cancelled: {reason}");
        }

        var now = DateTime.UtcNow;
        order.Status = ProductionOrderStatus.Cancelled;
        order.CancelledAt = now;
        order.UpdatedAt = now;

        _db.ProductionOrderStatusHistories.Add(new ProductionOrderStatusHistory
        {
            Id = Guid.NewGuid(),
            ProductionOrderId = order.Id,
            FromStatus = oldStatus,
            ToStatus = ProductionOrderStatus.Cancelled,
            ChangedById = userId,
            ChangedAt = now,
            Remarks = reason
        });

        // Notify Creator and Managers
        _db.Notifications.Add(new Notification
        {
            Id = Guid.NewGuid(),
            UserId = order.CreatedById,
            NotificationType = "PRODUCTION_ORDER_CANCELLED",
            Title = "Production Order Cancelled",
            Message = $"Production Order {order.OrderNumber} has been cancelled: {reason}",
            CreatedAt = now
        });

        await NotifyRolesAsync(new[] { "MANAGER" },
            "PRODUCTION_ORDER_CANCELLED",
            $"Production Order {order.OrderNumber} was cancelled: {reason}");

        await _db.SaveChangesAsync();

        await _auditLogService.LogAsync("PRODUCTION_ORDER_CANCEL", "ProductionOrder", order.Id,
            new { Status = oldStatus }, new { Status = order.Status, Reason = reason }, userId);

        return await GetByIdAsync(order.Id);
    }

    public async Task<ProductionOrderDto> StartAsync(Guid id, Guid userId, string? remarks = null)
    {
        var order = await _db.ProductionOrders
            .FirstOrDefaultAsync(o => o.Id == id)
            ?? throw new NotFoundException($"Production order '{id}' not found.");

        if (order.Status != ProductionOrderStatus.Approved)
            throw new ValidationException($"Cannot start production: Current status is '{order.Status}', expected '{ProductionOrderStatus.Approved}'.");

        var now = DateTime.UtcNow;
        var oldStatus = order.Status;
        order.Status = ProductionOrderStatus.InProduction;
        order.StartedById = userId;
        order.StartedAt = now;
        order.UpdatedAt = now;

        _db.ProductionOrderStatusHistories.Add(new ProductionOrderStatusHistory
        {
            Id = Guid.NewGuid(),
            ProductionOrderId = order.Id,
            FromStatus = oldStatus,
            ToStatus = ProductionOrderStatus.InProduction,
            ChangedById = userId,
            ChangedAt = now,
            Remarks = remarks ?? "Production execution started."
        });

        // Notify Managers
        await NotifyRolesAsync(new[] { "MANAGER" },
            "PRODUCTION_ORDER_STARTED",
            $"Production Order {order.OrderNumber} has moved to IN_PRODUCTION.");

        await _db.SaveChangesAsync();

        await _auditLogService.LogAsync("PRODUCTION_ORDER_START", "ProductionOrder", order.Id,
            new { Status = oldStatus }, new { Status = order.Status }, userId);

        return await GetByIdAsync(order.Id);
    }

    public async Task<int> ExpireStaleApprovedOrdersAsync(int? expiryHours = null, DateTime? asOf = null, CancellationToken cancellationToken = default)
    {
        var hours = expiryHours ?? _config.GetValue<int>("ProductionOrders:ApprovedExpiryHours", 72);
        if (hours <= 0) hours = 72;

        var referenceTime = asOf ?? DateTime.UtcNow;
        var cutoff = referenceTime.AddHours(-hours);

        var staleOrders = await _db.ProductionOrders
            .Where(o => o.Status == ProductionOrderStatus.Approved && o.ApprovedAt != null && o.ApprovedAt <= cutoff)
            .ToListAsync(cancellationToken);

        if (staleOrders.Count == 0) return 0;

        foreach (var order in staleOrders)
        {
            var oldStatus = order.Status;
            await _reservationService.ReleaseAllocationsForProductionOrderAsync(
                order.Id,
                $"Auto-cancelled: Approved but not started within {hours} hours.",
                cancellationToken);

            var now = DateTime.UtcNow;
            order.Status = ProductionOrderStatus.Cancelled;
            order.CancelledAt = now;
            order.UpdatedAt = now;

            _db.ProductionOrderStatusHistories.Add(new ProductionOrderStatusHistory
            {
                Id = Guid.NewGuid(),
                ProductionOrderId = order.Id,
                FromStatus = oldStatus,
                ToStatus = ProductionOrderStatus.Cancelled,
                ChangedById = null,
                ChangedAt = now,
                Remarks = $"Auto-cancelled: Approved but not started within {hours} hours."
            });

            _db.Notifications.Add(new Notification
            {
                Id = Guid.NewGuid(),
                UserId = order.CreatedById,
                NotificationType = "PRODUCTION_ORDER_EXPIRED",
                Title = "Production Order Expired",
                Message = $"Production Order {order.OrderNumber} expired and was cancelled after {hours} hours without starting.",
                CreatedAt = now
            });

            await _auditLogService.LogAsync("PRODUCTION_ORDER_EXPIRED", "ProductionOrder", order.Id,
                new { Status = oldStatus }, new { Status = order.Status, ExpiryHours = hours }, null);
        }

        await _db.SaveChangesAsync(cancellationToken);
        return staleOrders.Count;
    }

    private async Task<string> GenerateOrderNumberAsync()
    {
        var sql = """
            INSERT INTO number_sequences (name, last_value, updated_at)
            VALUES ('PROD-ORDER', 1, now())
            ON CONFLICT (name) DO UPDATE
            SET    last_value = number_sequences.last_value + 1,
                   updated_at = now()
            RETURNING last_value;
            """;

        var conn = _db.Database.GetDbConnection() as NpgsqlConnection
            ?? throw new InvalidOperationException("Expected NpgsqlConnection.");

        if (conn.State != System.Data.ConnectionState.Open)
            await conn.OpenAsync();

        await using var cmd = new NpgsqlCommand(sql, conn);
        var scalar = await cmd.ExecuteScalarAsync();
        var nextVal = scalar != null ? (long)scalar : 1L;

        return $"PO-{DateTime.UtcNow:yyyyMM}-{nextVal:D4}";
    }

    private async Task NotifyRolesAsync(string[] roleNames, string notifType, string message)
    {
        var users = await _db.Users
            .Where(u => u.IsActive && u.Roles.Any(r => roleNames.Contains(r.Name)))
            .ToListAsync();

        var now = DateTime.UtcNow;
        foreach (var user in users)
        {
            _db.Notifications.Add(new Notification
            {
                Id = Guid.NewGuid(),
                UserId = user.Id,
                NotificationType = notifType,
                Title = "Production Order Notice",
                Message = message,
                CreatedAt = now
            });
        }
    }

    private static ProductionOrderDto MapToDto(ProductionOrder o)
    {
        return new ProductionOrderDto
        {
            Id = o.Id,
            OrderNumber = o.OrderNumber,
            RecipeId = o.RecipeId,
            RecipeName = o.Recipe?.Name ?? "",
            RecipeVersion = o.RecipeVersion,
            ProductId = o.Recipe?.ProductId ?? Guid.Empty,
            ProductCode = o.Recipe?.Product?.MaterialCode ?? "",
            ProductName = o.Recipe?.Product?.Name ?? "",
            OutputUnitAbbreviation = o.Recipe?.OutputUnit?.Abbreviation ?? "",
            PlannedOutputQuantity = o.PlannedOutputQuantity,
            PlannedDate = o.PlannedDate,
            Status = o.Status,
            CreatedById = o.CreatedById,
            CreatedByName = o.CreatedBy?.FullName ?? "",
            ApprovedById = o.ApprovedById,
            ApprovedByName = o.ApprovedBy?.FullName,
            StartedById = o.StartedById,
            StartedByName = o.StartedBy?.FullName,
            Remarks = o.Remarks,
            ApprovedAt = o.ApprovedAt,
            StartedAt = o.StartedAt,
            CompletedAt = o.CompletedAt,
            CancelledAt = o.CancelledAt,
            RejectedAt = o.RejectedAt,
            CreatedAt = o.CreatedAt,
            UpdatedAt = o.UpdatedAt,
            Allocations = o.Allocations?.Select(a => new ProductionOrderBatchAllocationDto
            {
                Id = a.Id,
                RecipeLineId = a.RecipeLineId,
                MaterialId = a.MaterialId,
                MaterialCode = a.Material?.MaterialCode ?? "",
                MaterialName = a.Material?.Name ?? "",
                BatchId = a.BatchId,
                BatchNo = a.Batch?.BatchNo ?? "",
                LocationId = a.LocationId,
                LocationCode = a.Location?.Code,
                Quantity = a.Quantity,
                UnitAbbreviation = a.Material?.Unit?.Abbreviation ?? "",
                ExpiryDate = a.Batch?.ExpiryDate,
                Status = a.Status,
                AllocatedAt = a.AllocatedAt
            }).ToList() ?? new(),
            StatusHistories = o.StatusHistories?.OrderByDescending(h => h.ChangedAt).Select(h => new ProductionOrderStatusHistoryDto
            {
                Id = h.Id,
                FromStatus = h.FromStatus,
                ToStatus = h.ToStatus,
                ChangedById = h.ChangedById,
                ChangedByName = h.ChangedBy?.FullName,
                ChangedAt = h.ChangedAt,
                Remarks = h.Remarks
            }).ToList() ?? new()
        };
    }
}
