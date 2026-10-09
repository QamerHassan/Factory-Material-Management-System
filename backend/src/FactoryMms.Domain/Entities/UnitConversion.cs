using System;

namespace FactoryMms.Domain.Entities;

/// <summary>
/// Unit conversion factor: converts <see cref="FromUnitId"/> to <see cref="ToUnitId"/>.
/// A null <see cref="MaterialId"/> means the conversion is global (applies to all materials).
/// A non-null <see cref="MaterialId"/> overrides the global conversion for that specific material
/// (e.g. "1 carton = 24 pcs" for a specific product, vs a global "1 box = 12 pcs").
/// </summary>
public class UnitConversion
{
    public Guid Id { get; set; }

    /// <summary>The source unit (e.g. "BOX").</summary>
    public Guid FromUnitId { get; set; }

    /// <summary>The target unit (e.g. "PCS").</summary>
    public Guid ToUnitId { get; set; }

    /// <summary>
    /// Optional: restricts this conversion to a specific material.
    /// If null the conversion is global.
    /// </summary>
    public Guid? MaterialId { get; set; }

    /// <summary>
    /// Multiplication factor: FromUnit × Factor = ToUnit.
    /// Example: 1 BOX × 12 = 12 PCS, so Factor = 12.
    /// </summary>
    public decimal Factor { get; set; }

    public DateTime CreatedAt { get; set; }

    // ── Navigation ─────────────────────────────────────────────────────────

    public virtual Unit FromUnit { get; set; } = null!;
    public virtual Unit ToUnit { get; set; } = null!;
    public virtual Material? Material { get; set; }
}
