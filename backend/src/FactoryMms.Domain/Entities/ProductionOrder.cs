using System;
using System.Collections.Generic;

namespace FactoryMms.Domain.Entities;

public static class ProductionOrderStatus
{
    public const string Draft = "DRAFT";
    public const string PendingApproval = "PENDING_APPROVAL";
    public const string Approved = "APPROVED";
    public const string InProduction = "IN_PRODUCTION";
    public const string Completed = "COMPLETED";
    public const string Rejected = "REJECTED";
    public const string Cancelled = "CANCELLED";
}

/// <summary>
/// Represents a work order to produce finished goods using an active Recipe (BOM).
/// Tracks planning, approvals, ingredient/packaging allocations, and execution status.
/// </summary>
public class ProductionOrder
{
    public Guid Id { get; set; }

    /// <summary>Unique order sequence, e.g. PO-202610-0001.</summary>
    public string OrderNumber { get; set; } = null!;

    /// <summary>The recipe used for production.</summary>
    public Guid RecipeId { get; set; }

    /// <summary>Snapshot of recipe version at order creation/approval.</summary>
    public int RecipeVersion { get; set; }

    /// <summary>Target quantity of finished product to produce.</summary>
    public decimal PlannedOutputQuantity { get; set; }

    /// <summary>Scheduled production date.</summary>
    public DateTime PlannedDate { get; set; }

    /// <summary>Current state machine status.</summary>
    public string Status { get; set; } = ProductionOrderStatus.Draft;

    /// <summary>User who created the order (Role: PRODUCTION).</summary>
    public Guid CreatedById { get; set; }

    /// <summary>Manager who approved the order (Role: MANAGER, must differ from CreatedById).</summary>
    public Guid? ApprovedById { get; set; }

    /// <summary>Operator who started production (Role: PRODUCTION).</summary>
    public Guid? StartedById { get; set; }

    public string? Remarks { get; set; }

    public DateTime? ApprovedAt { get; set; }
    public DateTime? StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public DateTime? CancelledAt { get; set; }
    public DateTime? RejectedAt { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public int RowVersion { get; set; } = 0;

    // Navigation
    public virtual Recipe Recipe { get; set; } = null!;
    public virtual User CreatedBy { get; set; } = null!;
    public virtual User? ApprovedBy { get; set; }
    public virtual User? StartedBy { get; set; }

    public virtual ICollection<ProductionOrderStatusHistory> StatusHistories { get; set; } = new List<ProductionOrderStatusHistory>();
    public virtual ICollection<ProductionOrderBatchAllocation> Allocations { get; set; } = new List<ProductionOrderBatchAllocation>();
}
