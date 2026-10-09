using System;
using System.Collections.Generic;

namespace FactoryMms.Domain.Entities;

/// <summary>
/// Tracks a physical batch/lot of a material (inbound or produced).
/// Holds batch IDENTITY and METADATA only — NO QuantityRemaining counter.
/// Stock is always derived: SUM(inventory_stock.quantity) WHERE batch_id = this.Id.
/// </summary>
public class MaterialBatch
{
    public Guid Id { get; set; }

    public Guid MaterialId { get; set; }

    /// <summary>Internal batch reference (auto-generated or entered at gate IN).</summary>
    public string BatchNo { get; set; } = null!;

    /// <summary>Batch/lot number as printed on supplier packaging (optional).</summary>
    public string? SupplierBatchRef { get; set; }

    public DateTime? ManufacturedDate { get; set; }

    /// <summary>
    /// Expiry date. Null = non-perishable material or legacy opening batch.
    /// FEFO ordering uses this field (Phase B2).
    /// </summary>
    public DateTime? ExpiryDate { get; set; }

    /// <summary>
    /// AVAILABLE  — stock is available for OUT requests.
    /// QUARANTINE — received but pending QC release; stock not available for OUT (enforced in B2).
    /// CONSUMED   — all stock in this batch has been issued out.
    /// EXPIRED    — passed ExpiryDate; marked by background job (Phase B2).
    /// DISPOSED   — physically disposed (wastage).
    /// LEGACY     — opening-balance batch created by the legacy data migration.
    /// </summary>
    public string Status { get; set; } = "AVAILABLE";

    /// <summary>Links back to the gate IN request that created this batch.</summary>
    public Guid? SourceRequestId { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    // Navigation
    public virtual Material Material { get; set; } = null!;
    public virtual MaterialRequest? SourceRequest { get; set; }
    public virtual ICollection<InventoryStock> StockRows { get; set; } = new List<InventoryStock>();
    public virtual ICollection<InventoryTransaction> Transactions { get; set; } = new List<InventoryTransaction>();
    public virtual ICollection<RequestItemBatchAllocation> Allocations { get; set; } = new List<RequestItemBatchAllocation>();
}
