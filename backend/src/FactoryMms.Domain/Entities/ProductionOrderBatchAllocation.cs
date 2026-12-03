using System;

namespace FactoryMms.Domain.Entities;

/// <summary>
/// Tracks FEFO batch reservations of raw materials and packaging allocated to a production order upon manager approval.
/// Released on cancel, rejection, or 72h expiry; consumed in Phase C3 upon order completion.
/// </summary>
public class ProductionOrderBatchAllocation
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid ProductionOrderId { get; set; }

    public Guid? RecipeLineId { get; set; }

    public Guid MaterialId { get; set; }

    public Guid BatchId { get; set; }

    public Guid? StockId { get; set; }

    public Guid? LocationId { get; set; }

    public decimal Quantity { get; set; }

    /// <summary>
    /// ACTIVE    — reserved on stock (increments ReservedQuantity).
    /// CONSUMED  — issued out on completion (Phase C3).
    /// RELEASED  — reservation released (cancelled, rejected, or expired).
    /// </summary>
    public string Status { get; set; } = "ACTIVE";

    public DateTime AllocatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? ReleasedAt { get; set; }

    public string? ReleaseReason { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Navigation
    public virtual ProductionOrder ProductionOrder { get; set; } = null!;
    public virtual RecipeLine? RecipeLine { get; set; }
    public virtual Material Material { get; set; } = null!;
    public virtual MaterialBatch Batch { get; set; } = null!;
    public virtual InventoryStock? Stock { get; set; }
    public virtual StorageLocation? Location { get; set; }
}
