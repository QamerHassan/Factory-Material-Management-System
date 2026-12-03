using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using FactoryMms.Domain.Entities;

namespace FactoryMms.Application.Interfaces;

public class BatchAllocationDetailDto
{
    public Guid AllocationId { get; set; }
    public Guid RequestItemId { get; set; }
    public Guid BatchId { get; set; }
    public string BatchNo { get; set; } = "";
    public Guid? LocationId { get; set; }
    public string? LocationCode { get; set; }
    public decimal Quantity { get; set; }
    public DateTime? ExpiryDate { get; set; }
}

public interface IBatchReservationService
{
    /// <summary>
    /// Allocates batches for all items of an OUT request using FEFO order.
    /// Orders candidate stocks by ExpiryDate ASC NULLS LAST, CreatedAt ASC, Id ASC.
    /// Locks rows consistently (FOR UPDATE).
    /// Batches with status EXPIRED or QUARANTINE are never picked (unless manager override provided).
    /// Creates RequestItemBatchAllocation rows with status 'ACTIVE' and increments ReservedQuantity on InventoryStock.
    /// Idempotent: if ACTIVE allocations already exist for an item, skips.
    /// </summary>
    Task<List<BatchAllocationDetailDto>> AllocateFefoAsync(
        Guid requestId,
        Guid managerId,
        string? overrideReason = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Releases all ACTIVE allocations for a request, decrements ReservedQuantity on InventoryStock,
    /// and marks allocations as 'RELEASED' with released_at and releaseReason.
    /// Idempotent: if no ACTIVE allocations exist, no-op.
    /// </summary>
    Task ReleaseAllocationsForRequestAsync(
        Guid requestId,
        string releaseReason,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Releases all ACTIVE allocations associated with a specific batch (e.g. when batch expires),
    /// decrements ReservedQuantity on InventoryStock, and marks allocations as 'RELEASED'.
    /// Reverts affected READY_FOR_GATE requests back to PENDING_APPROVAL and notifies managers.
    /// Idempotent.
    /// </summary>
    Task<List<Guid>> ReleaseAllocationsForBatchAsync(
        Guid batchId,
        string releaseReason,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Allocates and reserves ingredients and packaging for a ProductionOrder using FEFO order.
    /// Locks candidate stock rows FOR UPDATE. Quarantined and expired batches are never allocated.
    /// All-or-nothing: if any material is short, rolls back and throws ConflictException (409 INSUFFICIENT_STOCK).
    /// </summary>
    Task<List<DTOs.ProductionOrders.ProductionOrderBatchAllocationDto>> AllocateFefoForProductionOrderAsync(
        Guid orderId,
        Guid managerId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Releases all ACTIVE allocations for a production order, decrements ReservedQuantity on InventoryStock,
    /// and marks allocations as 'RELEASED' with released_at and releaseReason.
    /// Idempotent: if no ACTIVE allocations exist, no-op.
    /// </summary>
    Task ReleaseAllocationsForProductionOrderAsync(
        Guid orderId,
        string releaseReason,
        CancellationToken cancellationToken = default);
}
