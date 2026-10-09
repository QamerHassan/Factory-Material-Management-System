using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FactoryMms.Application.DTOs.Common;
using FactoryMms.Application.DTOs.Inventory;
using FactoryMms.Application.Interfaces;
using FactoryMms.Domain.Entities;
using FactoryMms.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FactoryMms.Infrastructure.Services;

public class StockAdjustmentService : IStockAdjustmentService
{
    private readonly AppDbContext _db;
    private readonly ILogger<StockAdjustmentService> _logger;

    public StockAdjustmentService(AppDbContext db, ILogger<StockAdjustmentService> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task<StockAdjustmentDto> CreateAdjustmentAsync(CreateAdjustmentDto dto, Guid userId)
    {
        if (dto.Quantity <= 0)
        {
            throw new ArgumentException("Adjustment quantity must be greater than zero.");
        }

        var adjType = dto.AdjustmentType?.Trim().ToUpperInvariant();
        if (adjType != "IN" && adjType != "OUT")
        {
            throw new ArgumentException("Adjustment type must be either 'IN' or 'OUT'.");
        }

        if (string.IsNullOrWhiteSpace(dto.Reason))
        {
            throw new ArgumentException("Adjustment reason is required.");
        }

        var material = await _db.Materials
            .Include(m => m.StockRows)
            .Include(m => m.Unit)
            .FirstOrDefaultAsync(m => m.Id == dto.MaterialId);

        if (material == null)
        {
            throw new KeyNotFoundException("Material not found.");
        }

        if (!material.IsActive)
        {
            throw new InvalidOperationException("Cannot adjust inventory for an inactive material.");
        }

        // Two-phase check (Phase 1): Validate available stock at creation time for OUT
        if (adjType == "OUT")
        {
            var currentQty = material.StockRows.Sum(s => s.Quantity);
            if (currentQty < dto.Quantity)
            {
                throw new InvalidOperationException($"Insufficient stock for OUT adjustment. Current stock: {currentQty}, Requested: {dto.Quantity}.");
            }
        }

        var adj = new StockAdjustmentRequest
        {
            Id = Guid.NewGuid(),
            MaterialId = dto.MaterialId,
            AdjustmentType = adjType,
            Quantity = dto.Quantity,
            Reason = dto.Reason.Trim(),
            Status = "PENDING",
            CreatedBy = userId,
            CreatedAt = DateTime.UtcNow
        };

        _db.StockAdjustmentRequests.Add(adj);

        // Audit Log
        _db.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Action = "CREATE_STOCK_ADJUSTMENT",
            EntityName = "StockAdjustmentRequest",
            EntityId = adj.Id,
            NewValues = $"Created {adjType} adjustment request of {dto.Quantity} for material {material.MaterialCode}. Reason: {dto.Reason}",
            CreatedAt = DateTime.UtcNow
        });

        // Notify Managers
        var managerRole = await _db.Roles.Include(r => r.Users).FirstOrDefaultAsync(r => r.Name == "MANAGER");
        if (managerRole != null)
        {
            foreach (var mgr in managerRole.Users.Where(u => u.IsActive && u.Id != userId))
            {
                _db.Notifications.Add(new Notification
                {
                    Id = Guid.NewGuid(),
                    UserId = mgr.Id,
                    Title = "Stock Adjustment Request Pending",
                    Message = $"A new {adjType} adjustment of {dto.Quantity} {material.Unit?.Abbreviation} for {material.Name} requires your decision.",
                    NotificationType = "STOCK_ADJUSTMENT_PENDING",
                    IsRead = false,
                    CreatedAt = DateTime.UtcNow
                });
            }
        }

        await _db.SaveChangesAsync();

        var user = await _db.Users.FindAsync(userId);
        return MapToDto(adj, material, user?.FullName ?? user?.Username ?? "");
    }

    public async Task<PagedResult<StockAdjustmentDto>> GetAdjustmentsAsync(StockAdjustmentFilterParams filter)
    {
        var query = _db.StockAdjustmentRequests
            .AsNoTracking()
            .Include(a => a.Material).ThenInclude(m => m.Unit)
            .Include(a => a.CreatedByNavigation)
            .Include(a => a.DecidedByNavigation)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(filter.Status))
        {
            var st = filter.Status.Trim().ToUpperInvariant();
            query = query.Where(a => a.Status == st);
        }

        if (!string.IsNullOrWhiteSpace(filter.Type))
        {
            var tp = filter.Type.Trim().ToUpperInvariant();
            query = query.Where(a => a.AdjustmentType == tp);
        }

        if (filter.MaterialId.HasValue)
        {
            query = query.Where(a => a.MaterialId == filter.MaterialId.Value);
        }

        var total = await query.CountAsync();
        var items = await query
            .OrderByDescending(a => a.CreatedAt)
            .Skip((filter.Page - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .Select(a => new StockAdjustmentDto
            {
                Id = a.Id,
                MaterialId = a.MaterialId,
                MaterialCode = a.Material.MaterialCode,
                MaterialName = a.Material.Name,
                UnitAbbreviation = a.Material.Unit.Abbreviation,
                AdjustmentType = a.AdjustmentType,
                Quantity = a.Quantity,
                Reason = a.Reason,
                Status = a.Status,
                CreatedBy = a.CreatedBy,
                CreatedByName = a.CreatedByNavigation.FullName ?? a.CreatedByNavigation.Username,
                CreatedAt = a.CreatedAt,
                DecidedBy = a.DecidedBy,
                DecidedByName = a.DecidedByNavigation != null ? (a.DecidedByNavigation.FullName ?? a.DecidedByNavigation.Username) : null,
                DecidedAt = a.DecidedAt,
                DecisionRemarks = a.DecisionRemarks
            })
            .ToListAsync();

        return new PagedResult<StockAdjustmentDto>(items, total, filter.Page, filter.PageSize);
    }

    public async Task<StockAdjustmentDto> GetAdjustmentByIdAsync(Guid id)
    {
        var a = await _db.StockAdjustmentRequests
            .AsNoTracking()
            .Include(x => x.Material).ThenInclude(m => m.Unit)
            .Include(x => x.CreatedByNavigation)
            .Include(x => x.DecidedByNavigation)
            .FirstOrDefaultAsync(x => x.Id == id);

        if (a == null)
        {
            throw new KeyNotFoundException("Stock adjustment request not found.");
        }

        return new StockAdjustmentDto
        {
            Id = a.Id,
            MaterialId = a.MaterialId,
            MaterialCode = a.Material.MaterialCode,
            MaterialName = a.Material.Name,
            UnitAbbreviation = a.Material.Unit.Abbreviation,
            AdjustmentType = a.AdjustmentType,
            Quantity = a.Quantity,
            Reason = a.Reason,
            Status = a.Status,
            CreatedBy = a.CreatedBy,
            CreatedByName = a.CreatedByNavigation.FullName ?? a.CreatedByNavigation.Username,
            CreatedAt = a.CreatedAt,
            DecidedBy = a.DecidedBy,
            DecidedByName = a.DecidedByNavigation != null ? (a.DecidedByNavigation.FullName ?? a.DecidedByNavigation.Username) : null,
            DecidedAt = a.DecidedAt,
            DecisionRemarks = a.DecisionRemarks
        };
    }

    public async Task<StockAdjustmentDto> DecideAdjustmentAsync(Guid id, DecideAdjustmentDto dto, Guid managerUserId)
    {
        var action = dto.Action?.Trim().ToUpperInvariant();
        if (action != "APPROVED" && action != "REJECTED")
        {
            throw new ArgumentException("Action must be either 'APPROVED' or 'REJECTED'.");
        }

        using var tx = await _db.Database.BeginTransactionAsync();
        try
        {
            var adj = await _db.StockAdjustmentRequests
                .Include(a => a.Material).ThenInclude(m => m.Unit)
                .Include(a => a.CreatedByNavigation)
                .FirstOrDefaultAsync(a => a.Id == id);

            if (adj == null)
            {
                throw new KeyNotFoundException("Stock adjustment request not found.");
            }

            if (adj.Status != "PENDING")
            {
                throw new InvalidOperationException($"Cannot decide stock adjustment request in status '{adj.Status}'.");
            }

            // Segregation of duties: Creator cannot decide their own stock adjustment
            if (adj.CreatedBy == managerUserId)
            {
                throw new InvalidOperationException("Segregation of duties: Creator cannot decide their own stock adjustment request.");
            }

            var now = DateTime.UtcNow;

            if (action == "APPROVED")
            {
                // Find or create legacy/available batch for this material
                var batch = await _db.MaterialBatches
                    .Where(b => b.MaterialId == adj.MaterialId && (b.Status == "AVAILABLE" || b.Status == "LEGACY"))
                    .OrderBy(b => b.CreatedAt)
                    .FirstOrDefaultAsync();

                if (batch == null)
                {
                    // Create default legacy batch for adjustments if none exists
                    var mat = await _db.Materials.FindAsync(adj.MaterialId);
                    batch = new MaterialBatch
                    {
                        Id = Guid.NewGuid(),
                        MaterialId = adj.MaterialId,
                        BatchNo = $"LEGACY-{mat?.MaterialCode ?? adj.MaterialId.ToString().Substring(0, 8)}",
                        Status = "LEGACY",
                        CreatedAt = now,
                        UpdatedAt = now
                    };
                    _db.MaterialBatches.Add(batch);
                }

                // Two-phase check (Phase 2): Row-lock stock row and verify stock
                var stock = await _db.InventoryStocks
                    .FromSqlInterpolated($"SELECT * FROM inventory_stock WHERE material_id = {adj.MaterialId} AND batch_id = {batch.Id} AND location_id IS NULL FOR UPDATE")
                    .FirstOrDefaultAsync();

                if (stock == null)
                {
                    if (adj.AdjustmentType == "OUT")
                    {
                        // Check if any stock exists across batches
                        var totalStock = await _db.InventoryStocks.Where(s => s.MaterialId == adj.MaterialId).SumAsync(s => s.Quantity);
                        if (totalStock < adj.Quantity)
                        {
                            throw new InvalidOperationException("Cannot perform OUT adjustment: No inventory stock record exists for this material.");
                        }
                        // Use first stock row with positive balance
                        stock = await _db.InventoryStocks
                            .FromSqlInterpolated($"SELECT * FROM inventory_stock WHERE material_id = {adj.MaterialId} AND quantity > 0 ORDER BY updated_at ASC LIMIT 1 FOR UPDATE")
                            .FirstOrDefaultAsync();
                        if (stock == null)
                        {
                            throw new InvalidOperationException("Cannot perform OUT adjustment: No inventory stock record exists for this material.");
                        }
                    }
                    else
                    {
                        // Create stock row for IN
                        stock = new InventoryStock
                        {
                            Id = Guid.NewGuid(),
                            MaterialId = adj.MaterialId,
                            BatchId = batch.Id,
                            LocationId = null,
                            Quantity = 0m,
                            UpdatedAt = now
                        };
                        _db.InventoryStocks.Add(stock);
                    }
                }

                decimal stockBefore = stock.Quantity;
                decimal stockAfter;

                if (adj.AdjustmentType == "OUT")
                {
                    if (stockBefore < adj.Quantity)
                    {
                        throw new InvalidOperationException($"Insufficient stock for OUT adjustment. Current stock: {stockBefore}, Adjustment quantity: {adj.Quantity}.");
                    }
                    stockAfter = stockBefore - adj.Quantity;
                }
                else // IN
                {
                    stockAfter = stockBefore + adj.Quantity;
                }

                stock.Quantity = stockAfter;
                stock.UpdatedAt = now;

                // Append-only immutable ledger transaction
                var invTx = new InventoryTransaction
                {
                    Id = Guid.NewGuid(),
                    MaterialId = adj.MaterialId,
                    BatchId = stock.BatchId,
                    LocationId = stock.LocationId,
                    RequestId = null,
                    TransactionType = "ADJUSTMENT",
                    Quantity = adj.Quantity,
                    QuantityBefore = stockBefore,
                    QuantityAfter = stockAfter,
                    PerformedBy = managerUserId,
                    CreatedAt = now
                };
                _db.InventoryTransactions.Add(invTx);

                adj.Status = "APPROVED";
            }
            else // REJECTED
            {
                adj.Status = "REJECTED";
            }

            adj.DecidedBy = managerUserId;
            adj.DecidedAt = now;
            adj.DecisionRemarks = string.IsNullOrWhiteSpace(dto.Remarks) ? null : dto.Remarks.Trim();

            // Audit Log
            _db.AuditLogs.Add(new AuditLog
            {
                Id = Guid.NewGuid(),
                UserId = managerUserId,
                Action = $"DECIDE_STOCK_ADJUSTMENT_{action}",
                EntityName = "StockAdjustmentRequest",
                EntityId = adj.Id,
                NewValues = $"Stock adjustment {action} by manager. Remarks: {dto.Remarks}",
                CreatedAt = now
            });

            // Notify requester
            _db.Notifications.Add(new Notification
            {
                Id = Guid.NewGuid(),
                UserId = adj.CreatedBy,
                Title = $"Stock Adjustment {action}",
                Message = $"Your {adj.AdjustmentType} adjustment request for {adj.Quantity} {adj.Material.Unit?.Abbreviation} ({adj.Material.Name}) has been {action.ToLowerInvariant()}.",
                NotificationType = $"STOCK_ADJUSTMENT_{action}",
                IsRead = false,
                CreatedAt = now
            });

            await _db.SaveChangesAsync();
            await tx.CommitAsync();

            var manager = await _db.Users.FindAsync(managerUserId);
            return MapToDto(adj, adj.Material, adj.CreatedByNavigation.FullName ?? adj.CreatedByNavigation.Username, manager?.FullName ?? manager?.Username);
        }
        catch
        {
            await tx.RollbackAsync();
            throw;
        }
    }

    private static StockAdjustmentDto MapToDto(StockAdjustmentRequest adj, Material material, string createdByName, string? decidedByName = null)
    {
        return new StockAdjustmentDto
        {
            Id = adj.Id,
            MaterialId = adj.MaterialId,
            MaterialCode = material.MaterialCode,
            MaterialName = material.Name,
            UnitAbbreviation = material.Unit?.Abbreviation ?? "",
            AdjustmentType = adj.AdjustmentType,
            Quantity = adj.Quantity,
            Reason = adj.Reason,
            Status = adj.Status,
            CreatedBy = adj.CreatedBy,
            CreatedByName = createdByName,
            CreatedAt = adj.CreatedAt,
            DecidedBy = adj.DecidedBy,
            DecidedByName = decidedByName,
            DecidedAt = adj.DecidedAt,
            DecisionRemarks = adj.DecisionRemarks
        };
    }
}
