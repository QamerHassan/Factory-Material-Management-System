using System;

namespace FactoryMms.Domain.Entities;

public partial class StockAdjustmentRequest
{
    public Guid Id { get; set; }

    public Guid MaterialId { get; set; }

    public string AdjustmentType { get; set; } = null!;

    public decimal Quantity { get; set; }

    public string Reason { get; set; } = null!;

    public string Status { get; set; } = "PENDING";

    public Guid CreatedBy { get; set; }

    public DateTime CreatedAt { get; set; }

    public Guid? DecidedBy { get; set; }

    public DateTime? DecidedAt { get; set; }

    public string? DecisionRemarks { get; set; }

    public virtual Material Material { get; set; } = null!;

    public virtual User CreatedByNavigation { get; set; } = null!;

    public virtual User? DecidedByNavigation { get; set; }
}
