using System;
using System.Collections.Generic;

namespace FactoryMms.Domain.Entities;

/// <summary>
/// Bill of Materials (BOM) recipe for a FINISHED_GOOD or SEMI_FINISHED material.
/// Defines the standard batch output and required ingredients.
/// </summary>
public class Recipe
{
    public Guid Id { get; set; }

    /// <summary>
    /// The material produced by this recipe (must be FINISHED_GOOD or SEMI_FINISHED).
    /// </summary>
    public Guid ProductId { get; set; }

    /// <summary>
    /// Descriptive name of the recipe (e.g. "Chocolate Cake - Standard Batch").
    /// </summary>
    public string Name { get; set; } = null!;

    public string? Description { get; set; }

    /// <summary>
    /// Output yield for the standard batch (e.g. 10.0).
    /// </summary>
    public decimal OutputQuantity { get; set; }

    /// <summary>
    /// Unit of measure for the output quantity (e.g. PCS, BOX, KG).
    /// </summary>
    public Guid OutputUnitId { get; set; }

    /// <summary>
    /// Expected yield percentage or standard yield factor (e.g. 100.0%).
    /// </summary>
    public decimal ExpectedYield { get; set; } = 100m;

    /// <summary>
    /// Version number (starts at 1; auto-increments for new versions of the same product).
    /// </summary>
    public int Version { get; set; } = 1;

    /// <summary>
    /// DRAFT | ACTIVE | RETIRED
    /// Enforced rule: Only one ACTIVE recipe version per product at any time.
    /// </summary>
    public string Status { get; set; } = "DRAFT";

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    // ── Navigation ─────────────────────────────────────────────────────────

    public virtual Material Product { get; set; } = null!;

    public virtual Unit OutputUnit { get; set; } = null!;

    public virtual ICollection<RecipeLine> Lines { get; set; } = new List<RecipeLine>();
}
