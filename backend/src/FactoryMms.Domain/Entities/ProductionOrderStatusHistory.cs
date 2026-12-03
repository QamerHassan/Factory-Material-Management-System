using System;

namespace FactoryMms.Domain.Entities;

/// <summary>
/// Immutable audit history of production order lifecycle state changes.
/// </summary>
public class ProductionOrderStatusHistory
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid ProductionOrderId { get; set; }

    public string FromStatus { get; set; } = null!;

    public string ToStatus { get; set; } = null!;

    public Guid? ChangedById { get; set; }

    public DateTime ChangedAt { get; set; } = DateTime.UtcNow;

    public string? Remarks { get; set; }

    // Navigation
    public virtual ProductionOrder ProductionOrder { get; set; } = null!;
    public virtual User? ChangedBy { get; set; }
}
