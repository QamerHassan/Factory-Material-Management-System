using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FactoryMms.Application.DTOs.Requests;
using FactoryMms.Application.Exceptions;
using FactoryMms.Application.Interfaces;
using FactoryMms.Domain.Entities;
using FactoryMms.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FactoryMms.Infrastructure.Services;

public class BatchReservationService : IBatchReservationService
{
    private readonly AppDbContext _db;
    private readonly ILogger<BatchReservationService> _logger;

    public BatchReservationService(
        AppDbContext db,
        ILogger<BatchReservationService> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task<List<BatchAllocationDetailDto>> AllocateFefoAsync(
        Guid requestId,
        Guid managerId,
        string? overrideReason = null,
        CancellationToken cancellationToken = default)
    {
        var request = await _db.MaterialRequests
            .Include(r => r.RequestItems)
                .ThenInclude(ri => ri.Material)
            .FirstOrDefaultAsync(r => r.Id == requestId, cancellationToken)
            ?? throw new NotFoundException($"Request with ID '{requestId}' not found.");

        if (request.RequestType != RequestType.Out)
        {
            return new List<BatchAllocationDetailDto>();
        }

        var shouldManageTx = _db.Database.CurrentTransaction == null;
        var tx = shouldManageTx ? await _db.Database.BeginTransactionAsync(cancellationToken) : null;
        try
        {
            var result = new List<BatchAllocationDetailDto>();
            var now = DateTime.UtcNow;

        foreach (var item in request.RequestItems)
        {
            decimal needed = item.ActualQuantity ?? item.RequestedQuantity;
            if (needed <= 0) continue;

            // Idempotency: check if ACTIVE allocations already satisfy this item
            var existingAllocs = await _db.RequestItemBatchAllocations
                .Include(a => a.Batch)
                .Include(a => a.Location)
                .Where(a => a.RequestItemId == item.Id && a.Status == "ACTIVE")
                .ToListAsync(cancellationToken);

            decimal alreadyAllocated = existingAllocs.Sum(a => a.Quantity);
            if (alreadyAllocated >= needed)
            {
                result.AddRange(existingAllocs.Select(a => new BatchAllocationDetailDto
                {
                    AllocationId = a.Id,
                    RequestItemId = item.Id,
                    BatchId = a.BatchId,
                    BatchNo = a.Batch.BatchNo,
                    LocationId = a.LocationId,
                    LocationCode = a.Location?.Code,
                    Quantity = a.Quantity,
                    ExpiryDate = a.Batch.ExpiryDate
                }));
                continue;
            }

            decimal remainingNeeded = needed - alreadyAllocated;

            // Take row-level lock on inventory_stock rows for this material to prevent race conditions during concurrent approval
            await _db.Database.ExecuteSqlRawAsync(
                "SELECT id FROM inventory_stock WHERE material_id = {0} FOR UPDATE",
                new object[] { item.MaterialId },
                cancellationToken);

            // FEFO candidate query: AVAILABLE or LEGACY batches, not expired, quantity > reserved_quantity
            // Ordered by ExpiryDate ASC NULLS LAST, CreatedAt ASC, BatchId, LocationId, Id
            var candidateStocks = await _db.InventoryStocks
                .Include(s => s.Batch)
                .Include(s => s.Location)
                .Where(s => s.MaterialId == item.MaterialId &&
                            s.Quantity > s.ReservedQuantity &&
                            (s.Batch.Status == "AVAILABLE" || s.Batch.Status == "LEGACY") &&
                            (s.Batch.ExpiryDate == null || s.Batch.ExpiryDate > now))
                .OrderBy(s => s.Batch.ExpiryDate ?? DateTime.MaxValue)
                .ThenBy(s => s.Batch.CreatedAt)
                .ThenBy(s => s.BatchId)
                .ThenBy(s => s.LocationId)
                .ThenBy(s => s.Id)
                .ToListAsync(cancellationToken);

            decimal totalAvailable = candidateStocks.Sum(s => s.Quantity - s.ReservedQuantity);

            if (totalAvailable < remainingNeeded)
            {
                var matName = item.Material?.Name ?? item.MaterialId.ToString();
                throw new ConflictException(
                    $"INSUFFICIENT_STOCK: Required {remainingNeeded:F3} of '{matName}', but only {totalAvailable:F3} available in non-expired batches.");
            }

            // Handle manager override audit if supplied
            if (!string.IsNullOrWhiteSpace(overrideReason))
            {
                _db.AuditLogs.Add(new AuditLog
                {
                    Id = Guid.NewGuid(),
                    UserId = managerId,
                    Action = "FEFO_OVERRIDE",
                    EntityName = "MaterialRequest",
                    EntityId = requestId,
                    NewValues = System.Text.Json.JsonSerializer.Serialize(new
                    {
                        overrideReason = overrideReason.Trim(),
                        materialId = item.MaterialId,
                        requestedQty = needed
                    }),
                    CreatedAt = now
                });
            }

            // Allocate in strict FEFO order
            foreach (var cand in candidateStocks)
            {
                if (remainingNeeded <= 0) break;

                decimal available = cand.Quantity - cand.ReservedQuantity;
                if (available <= 0) continue;

                decimal allocQty = Math.Min(remainingNeeded, available);
                cand.ReservedQuantity += allocQty;
                cand.UpdatedAt = now;
                remainingNeeded -= allocQty;

                var alloc = new RequestItemBatchAllocation
                {
                    Id = Guid.NewGuid(),
                    RequestItemId = item.Id,
                    BatchId = cand.BatchId,
                    StockId = cand.Id,
                    LocationId = cand.LocationId,
                    Quantity = allocQty,
                    Status = "ACTIVE",
                    AllocatedAt = now,
                    CreatedAt = now
                };

                _db.RequestItemBatchAllocations.Add(alloc);

                result.Add(new BatchAllocationDetailDto
                {
                    AllocationId = alloc.Id,
                    RequestItemId = item.Id,
                    BatchId = cand.BatchId,
                    BatchNo = cand.Batch.BatchNo,
                    LocationId = cand.LocationId,
                    LocationCode = cand.Location?.Code,
                    Quantity = allocQty,
                    ExpiryDate = cand.Batch.ExpiryDate
                });
            }
        }

        await _db.SaveChangesAsync(cancellationToken);
        if (tx != null) await tx.CommitAsync(cancellationToken);
        return result;
    }
    catch
    {
        if (tx != null) await tx.RollbackAsync(cancellationToken);
        throw;
    }
    finally
    {
        if (tx != null) await tx.DisposeAsync();
    }
}

    public async Task ReleaseAllocationsForRequestAsync(
        Guid requestId,
        string releaseReason,
        CancellationToken cancellationToken = default)
    {
        var itemIds = await _db.RequestItems
            .Where(i => i.RequestId == requestId)
            .Select(i => i.Id)
            .ToListAsync(cancellationToken);

        if (itemIds.Count == 0) return;

        var activeAllocs = await _db.RequestItemBatchAllocations
            .Include(a => a.Stock)
            .Where(a => itemIds.Contains(a.RequestItemId) && a.Status == "ACTIVE")
            .ToListAsync(cancellationToken);

        if (activeAllocs.Count == 0) return; // Idempotent no-op

        var now = DateTime.UtcNow;
        foreach (var alloc in activeAllocs)
        {
            alloc.Status = "RELEASED";
            alloc.ReleasedAt = now;
            alloc.ReleaseReason = releaseReason;

            if (alloc.Stock != null)
            {
                alloc.Stock.ReservedQuantity = Math.Max(0m, alloc.Stock.ReservedQuantity - alloc.Quantity);
                alloc.Stock.UpdatedAt = now;
            }
            else if (alloc.StockId.HasValue)
            {
                var stock = await _db.InventoryStocks.FindAsync(new object[] { alloc.StockId.Value }, cancellationToken);
                if (stock != null)
                {
                    stock.ReservedQuantity = Math.Max(0m, stock.ReservedQuantity - alloc.Quantity);
                    stock.UpdatedAt = now;
                }
            }
        }

        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<List<Guid>> ReleaseAllocationsForBatchAsync(
        Guid batchId,
        string releaseReason,
        CancellationToken cancellationToken = default)
    {
        var activeAllocs = await _db.RequestItemBatchAllocations
            .Include(a => a.Stock)
            .Include(a => a.RequestItem)
                .ThenInclude(ri => ri.Request)
            .Where(a => a.BatchId == batchId && a.Status == "ACTIVE")
            .ToListAsync(cancellationToken);

        if (activeAllocs.Count == 0) return new List<Guid>();

        var now = DateTime.UtcNow;
        var affectedRequestIds = new HashSet<Guid>();

        foreach (var alloc in activeAllocs)
        {
            alloc.Status = "RELEASED";
            alloc.ReleasedAt = now;
            alloc.ReleaseReason = releaseReason;

            if (alloc.Stock != null)
            {
                alloc.Stock.ReservedQuantity = Math.Max(0m, alloc.Stock.ReservedQuantity - alloc.Quantity);
                alloc.Stock.UpdatedAt = now;
            }
            else if (alloc.StockId.HasValue)
            {
                var stock = await _db.InventoryStocks.FindAsync(new object[] { alloc.StockId.Value }, cancellationToken);
                if (stock != null)
                {
                    stock.ReservedQuantity = Math.Max(0m, stock.ReservedQuantity - alloc.Quantity);
                    stock.UpdatedAt = now;
                }
            }

            if (alloc.RequestItem?.Request != null)
            {
                var req = alloc.RequestItem.Request;
                if (req.Status == RequestStatus.ReadyForGate)
                {
                    affectedRequestIds.Add(req.Id);
                    req.Status = RequestStatus.PendingApproval;
                    req.UpdatedAt = now;
                    req.RowVersion++;

                    _db.RequestStatusHistories.Add(new RequestStatusHistory
                    {
                        Id = Guid.NewGuid(),
                        RequestId = req.Id,
                        FromStatus = RequestStatus.ReadyForGate,
                        ToStatus = RequestStatus.PendingApproval,
                        ChangedBy = null,
                        Comment = $"Reverted to PENDING_APPROVAL: allocated batch has expired or become unavailable ({releaseReason}).",
                        ChangedAt = now
                    });
                }
            }
        }

        await _db.SaveChangesAsync(cancellationToken);
        return affectedRequestIds.ToList();
    }
}
