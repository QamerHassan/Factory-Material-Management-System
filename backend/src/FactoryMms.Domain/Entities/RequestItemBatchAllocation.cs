using System;

namespace FactoryMms.Domain.Entities;

/// <summary>
/// Tracks batch-level FEFO reservation for an OUT request item.
/// Created at manager approval; consumed at gate completion; released on cancel/rejection/expiry.
/// </summary>
public class RequestItemBatchAllocation
{
    public Guid Id { get; set; }

    /// <summary>The request item this allocation belongs to.</summary>
    public Guid RequestItemId { get; set; }

    /// <summary>The batch that has been reserved.</summary>
    public Guid BatchId { get; set; }

    /// <summary>The specific stock row (batch+location) from which the quantity is reserved.</summary>
    public Guid? StockId { get; set; }

    /// <summary>Storage location of the reserved batch stock. Null for location-untracked legacy rows.</summary>
    public Guid? LocationId { get; set; }

    /// <summary>Quantity reserved from this batch for this request item.</summary>
    public decimal Quantity { get; set; }

    /// <summary>
    /// ACTIVE    — currently reserved (not yet consumed or released).
    /// CONSUMED  — gate completion consumed this allocation.
    /// RELEASED  — reservation released (request cancelled / rejected / expired / variance revert).
    /// REALLOC   — superseded by a fresh allocation after re-approval.
    /// </summary>
    public string Status { get; set; } = "ACTIVE";

    public DateTime AllocatedAt { get; set; }
    public DateTime? ReleasedAt { get; set; }
    public string? ReleaseReason { get; set; }
    public DateTime CreatedAt { get; set; }

    // Navigation
    public virtual RequestItem RequestItem { get; set; } = null!;
    public virtual MaterialBatch Batch { get; set; } = null!;
    public virtual InventoryStock? Stock { get; set; }
    public virtual StorageLocation? Location { get; set; }
}
