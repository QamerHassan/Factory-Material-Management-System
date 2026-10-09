using System;

namespace FactoryMms.Domain.Entities;

/// <summary>
/// Individual ingredient line item in a Recipe (BOM).
/// Ingredients can be RAW_MATERIAL, PACKAGING, or SEMI_FINISHED.
/// </summary>
public class RecipeLine
{
    public Guid Id { get; set; }

    public Guid RecipeId { get; set; }

    /// <summary>
    /// Material ID of the ingredient (must be RAW_MATERIAL, PACKAGING, or SEMI_FINISHED).
    /// </summary>
    public Guid MaterialId { get; set; }

    /// <summary>
    /// Required ingredient quantity for standard batch output.
    /// </summary>
    public decimal Quantity { get; set; }

    /// <summary>
    /// Unit of measure for the ingredient quantity in the recipe.
    /// Converts to material's stock unit via UnitConversion table.
    /// </summary>
    public Guid UnitId { get; set; }

    /// <summary>
    /// Allowed process wastage percentage (e.g. 2.0% for dough/sugar loss).
    /// Used when calculating gross requirements.
    /// </summary>
    public decimal AllowedWastagePercentage { get; set; } = 0m;

    public string? Notes { get; set; }

    // ── Navigation ─────────────────────────────────────────────────────────

    public virtual Recipe Recipe { get; set; } = null!;

    public virtual Material Material { get; set; } = null!;

    public virtual Unit Unit { get; set; } = null!;
}
