using System;

namespace FactoryMms.Domain.Entities;

/// <summary>
/// Immutable ledger row. Every stock change records batch_id and location_id.
/// QuantityBefore / QuantityAfter are per-(material, batch, location) — not material totals.
/// </summary>
public partial class InventoryTransaction
{
    public Guid Id { get; set; }

    public long Seq { get; set; }

    public Guid MaterialId { get; set; }

    /// <summary>The batch affected by this transaction. Every transaction must reference a batch.</summary>
    public Guid BatchId { get; set; }

    /// <summary>Storage location affected. Null = location not tracked (legacy transactions).</summary>
    public Guid? LocationId { get; set; }

    public Guid? RequestId { get; set; }

    public string TransactionType { get; set; } = null!;

    public decimal Quantity { get; set; }

    /// <summary>Stock quantity for this (material, batch, location) row BEFORE this transaction.</summary>
    public decimal QuantityBefore { get; set; }

    /// <summary>Stock quantity for this (material, batch, location) row AFTER this transaction.</summary>
    public decimal QuantityAfter { get; set; }

    public Guid PerformedBy { get; set; }

    public DateTime CreatedAt { get; set; }

    // Navigation
    public virtual Material Material { get; set; } = null!;
    public virtual MaterialBatch Batch { get; set; } = null!;
    public virtual StorageLocation? Location { get; set; }
    public virtual User PerformedByNavigation { get; set; } = null!;
    public virtual MaterialRequest? Request { get; set; }
}
