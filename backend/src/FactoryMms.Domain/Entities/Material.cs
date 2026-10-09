using System;
using System.Collections.Generic;

namespace FactoryMms.Domain.Entities;

public partial class Material
{
    public Guid Id { get; set; }

    public string MaterialCode { get; set; } = null!;

    public string Name { get; set; } = null!;

    public string? Description { get; set; }

    public Guid CategoryId { get; set; }

    public Guid UnitId { get; set; }

    public decimal MinimumStock { get; set; }

    public decimal? MaximumStock { get; set; }

    public decimal? GateVarianceTolerancePct { get; set; }

    public bool IsActive { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    // ── Phase A: Sweets & Bakery domain additions ─────────────────────────

    /// <summary>
    /// RAW_MATERIAL | PACKAGING | FINISHED_GOOD | SEMI_FINISHED
    /// Stored as string in DB for readability; validated at application layer.
    /// </summary>
    public string MaterialType { get; set; } = "RAW_MATERIAL";

    /// <summary>Whether this material can expire (most bakery inputs do).</summary>
    public bool IsPerishable { get; set; } = false;

    /// <summary>
    /// Standard shelf life in days (null if not applicable / non-perishable).
    /// Used to compute a default expiry when a batch is received.
    /// </summary>
    public int? ShelfLifeDays { get; set; }

    /// <summary>
    /// Required storage condition: DRY | COLD | FROZEN | AMBIENT
    /// Defaults to DRY. Used for location validation in Phase B.
    /// </summary>
    public string StorageType { get; set; } = "DRY";

    // ── Navigation ────────────────────────────────────────────────────────

    public virtual MaterialCategory Category { get; set; } = null!;

    /// <summary>
    /// Stock rows for this material — one row per (batch, location).
    /// Material total = StockRows.Sum(r => r.Quantity).
    /// </summary>
    public virtual ICollection<InventoryStock> StockRows { get; set; } = new List<InventoryStock>();

    public virtual ICollection<InventoryTransaction> InventoryTransactions { get; set; } = new List<InventoryTransaction>();

    public virtual ICollection<RequestItem> RequestItems { get; set; } = new List<RequestItem>();

    public virtual Unit Unit { get; set; } = null!;

    /// <summary>All batches/lots ever received or produced for this material.</summary>
    public virtual ICollection<MaterialBatch> Batches { get; set; } = new List<MaterialBatch>();
}

