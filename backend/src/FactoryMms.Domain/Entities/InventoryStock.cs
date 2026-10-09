using System;
using System.Collections.Generic;

namespace FactoryMms.Domain.Entities;

/// <summary>
/// Stock on-hand per (material, batch, storage_location).
/// Material-level total = SUM(quantity) WHERE material_id = X.
/// This is the SINGLE SOURCE OF TRUTH for stock.
/// Available = quantity - reserved_quantity.
/// </summary>
public partial class InventoryStock
{
    public Guid Id { get; set; }

    public Guid MaterialId { get; set; }

    /// <summary>
    /// The batch this stock row belongs to.
    /// Every stock row must reference a batch (including legacy opening batches).
    /// </summary>
    public Guid BatchId { get; set; }

    /// <summary>
    /// Physical storage location. Null = location not tracked (legacy rows).
    /// </summary>
    public Guid? LocationId { get; set; }

    /// <summary>Total physical quantity on hand (includes reserved).</summary>
    public decimal Quantity { get; set; }

    /// <summary>
    /// Quantity currently reserved by active OUT request allocations.
    /// CHECK: reserved_quantity >= 0 AND quantity >= reserved_quantity.
    /// Available = Quantity - ReservedQuantity.
    /// </summary>
    public decimal ReservedQuantity { get; set; }

    /// <summary>Computed: quantity available for new OUT requests (quantity - reserved_quantity).</summary>
    public decimal AvailableQuantity => Quantity - ReservedQuantity;

    public DateTime UpdatedAt { get; set; }

    // Navigation
    public virtual Material Material { get; set; } = null!;
    public virtual MaterialBatch Batch { get; set; } = null!;
    public virtual StorageLocation? Location { get; set; }
    public virtual ICollection<RequestItemBatchAllocation> Allocations { get; set; } = new List<RequestItemBatchAllocation>();
}

