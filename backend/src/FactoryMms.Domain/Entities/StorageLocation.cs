using System;
using System.Collections.Generic;

namespace FactoryMms.Domain.Entities;

/// <summary>
/// Represents a physical or logical storage location within the factory
/// (e.g. Dry Store, Cold Room, Freezer, Ambient Shelf).
/// Additive — Phase A: Sweets &amp; Bakery domain.
/// </summary>
public class StorageLocation
{
    public Guid Id { get; set; }

    /// <summary>Short code, e.g. "DRY-01", "COLD-01".</summary>
    public string Code { get; set; } = null!;

    public string Name { get; set; } = null!;

    public string? Description { get; set; }

    /// <summary>
    /// One of DRY | COLD | FROZEN | AMBIENT — mirrors Material.StorageType
    /// so we can validate a material is stored in the right location type.
    /// </summary>
    public string StorageType { get; set; } = "DRY";

    public decimal? CapacityKg { get; set; }

    /// <summary>
    /// Minimum temperature in Celsius (null = not temperature-controlled).
    /// Relevant for COLD and FROZEN storage types.
    /// </summary>
    public decimal? MinTempC { get; set; }

    /// <summary>
    /// Maximum temperature in Celsius (null = not temperature-controlled).
    /// Relevant for COLD and FROZEN storage types.
    /// </summary>
    public decimal? MaxTempC { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }
}
